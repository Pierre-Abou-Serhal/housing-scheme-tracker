namespace Common.Settings;

/// <summary>Sign-in, password and session rules (FSD §4.6, TSD §8.4).</summary>
public sealed class AuthSettings
{
    public const String SectionName = "Auth";

    /// <summary>A session ends after this many minutes without activity.</summary>
    public Int32 SessionMinutes { get; set; } = 30;

    /// <summary>Failed sign-ins in a row that lock the account.</summary>
    public Int32 LockoutThreshold { get; set; } = 5;

    public Int32 LockoutMinutes { get; set; } = 15;

    public Int32 TemporaryPasswordHours { get; set; } = 72;
}

/// <summary>Rate limits (TSD §5.1).</summary>
public sealed class RateLimitSettings
{
    public const String SectionName = "RateLimit";

    /// <summary>Sign-in attempts allowed per minute from one IP address.</summary>
    public Int32 SignInPerMinute { get; set; } = 10;
}

/// <summary>Operator API (FSD §10.9, TSD §5.1).</summary>
public sealed class OperatorSettings
{
    public const String SectionName = "Operator";

    /// <summary>
    /// <c>sha256:</c> followed by the lower-case hex SHA-256 of the operator key. When empty, the
    /// operator API refuses every call.
    /// </summary>
    public String ApiKeyHash { get; set; } = String.Empty;
}

/// <summary>Which proxy addresses are trusted to report the client's IP address and scheme (TSD §5.5).</summary>
public sealed class ForwardedHeadersSettings
{
    public const String SectionName = "ForwardedHeaders";

    /// <summary>
    /// Comma-separated networks in CIDR form. The default covers every private range Docker uses for
    /// its networks, so it works whatever subnet Docker picks; the API port is never published, so only
    /// containers on the same network (Caddy) can reach it.
    /// </summary>
    public String KnownNetworks { get; set; } = "172.16.0.0/12,10.0.0.0/8,192.168.0.0/16";
}
