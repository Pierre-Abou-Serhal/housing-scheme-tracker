using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Common.Constants;
using Common.Settings;
using housing_scheme_tracker_backend.Middleware;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace housing_scheme_tracker_backend.Security;

/// <summary>
/// Authenticates the platform operator with <c>Authorization: Bearer &lt;key&gt;</c> (FSD §10.9, TSD §5.1).
/// Only a SHA-256 hash of the key is configured, and it is compared in constant time. Used only by the
/// operator endpoints; user endpoints never accept it.
/// </summary>
public sealed class OperatorKeyAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptionsMonitor<OperatorSettings> operatorSettings)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const String SchemeName = "OperatorKey";
    private const String BearerPrefix = "Bearer ";
    private const String HashPrefix = "sha256:";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        String configured = operatorSettings.CurrentValue.ApiKeyHash.Trim();
        String header = Request.Headers.Authorization.ToString();

        if (configured.Length == 0
            || !configured.StartsWith(HashPrefix, StringComparison.OrdinalIgnoreCase)
            || !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        Byte[] expected;
        try
        {
            expected = Convert.FromHexString(configured[HashPrefix.Length..]);
        }
        catch (FormatException)
        {
            Logger.LogError("Operator:ApiKeyHash is not a valid sha256 hex value; the operator API is disabled.");
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        Byte[] actual = SHA256.HashData(Encoding.UTF8.GetBytes(header[BearerPrefix.Length..].Trim()));

        if (!CryptographicOperations.FixedTimeEquals(actual, expected))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid operator key."));
        }

        ClaimsPrincipal principal = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Platform operator")], SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        ErrorResponses.WriteAsync(Context, ErrorCodes.Unauthenticated, "A valid operator key is required.");
}
