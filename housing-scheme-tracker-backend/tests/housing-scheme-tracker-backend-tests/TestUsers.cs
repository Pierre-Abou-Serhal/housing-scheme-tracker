using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Common.Enums;
using housing_scheme_tracker_bal.Users;
using housing_scheme_tracker_dal.Documents;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Shouldly;

namespace housing_scheme_tracker_backend_tests;

/// <summary>Helpers that create organisations and users and sign them in, through the real API.</summary>
public static class TestUsers
{
    public const String Password = "Correct-Horse-Battery-9";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper) },
    };

    public sealed record OrganisationBody(Guid Id, String Name, String Slug);

    public sealed record AdminBody(Guid Id, String Name, String Email, Role Role);

    public sealed record CreatedOrganisation(OrganisationBody Organisation, AdminBody Admin, String TemporaryPassword, DateTimeOffset TemporaryPasswordExpiresAt);

    public sealed record SessionUserBody(Guid Id, String Name, String Email, Role Role, Boolean MustChangePassword);

    public sealed record SessionOrganisationBody(Guid Id, String Name);

    public sealed record SessionBody(SessionUserBody User, SessionOrganisationBody Organisation, String CsrfToken);

    public sealed record ErrorBody(ErrorDetail Error);

    public sealed record ErrorDetail(String Code, String Message, String TraceId, List<FieldDetail>? Fields);

    public sealed record FieldDetail(String Field, String Rule, String Message);

    /// <summary>A signed-in browser: its cookies, and the CSRF token to send on changes.</summary>
    public sealed record SignedIn(HttpClient Client, SessionBody Session)
    {
        public Task<HttpResponseMessage> PostAsync(String path, Object? body = null) => SendAsync(HttpMethod.Post, path, body ?? new { });

        public Task<HttpResponseMessage> PutAsync(String path, Object body) => SendAsync(HttpMethod.Put, path, body);

        public Task<HttpResponseMessage> DeleteAsync(String path) => SendAsync(HttpMethod.Delete, path, null);

        public Task<HttpResponseMessage> SendPatchAsync(String path, Object body) => SendAsync(HttpMethod.Patch, path, body);

        private Task<HttpResponseMessage> SendAsync(HttpMethod method, String path, Object? body)
        {
            HttpRequestMessage request = new(method, path);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            request.Headers.Add("X-CSRF-Token", Session.CsrfToken);
            return Client.SendAsync(request);
        }
    }

    public static HttpClient OperatorClient(TestApiFactory factory)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestApiFactory.OperatorKey);
        return client;
    }

    /// <summary>Creates an organisation through the operator API, with a unique name and Admin email.</summary>
    public static async Task<CreatedOrganisation> CreateOrganisationAsync(TestApiFactory factory, String? name = null)
    {
        String unique = Guid.NewGuid().ToString("N")[..8];
        using HttpClient client = OperatorClient(factory);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/operator/organisations", new
        {
            organisationName = name ?? $"Acme Homes {unique}",
            adminName = "Alex Morgan",
            adminEmail = $"alex.{unique}@acme-homes.test",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CreatedOrganisation>(Json))!;
    }

    public static async Task<HttpResponseMessage> SignInRawAsync(HttpClient client, String email, String password) =>
        await client.PostAsJsonAsync("/api/v1/auth/sign-in", new { email, password });

    public static async Task<SignedIn> SignInAsync(TestApiFactory factory, String email, String password)
    {
        HttpClient client = factory.CreateClient();
        HttpResponseMessage response = await SignInRawAsync(client, email, password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return new SignedIn(client, (await response.Content.ReadFromJsonAsync<SessionBody>(Json))!);
    }

    /// <summary>Creates an organisation and signs its Admin in with a permanent password.</summary>
    public static async Task<(CreatedOrganisation Organisation, SignedIn Admin)> CreateSignedInAdminAsync(TestApiFactory factory)
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        SignedIn admin = await SignInAsync(factory, organisation.Admin.Email, organisation.TemporaryPassword);

        HttpResponseMessage changed = await admin.PostAsync("/api/v1/auth/change-password", new { newPassword = Password });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await changed.Content.ReadAsStringAsync());

        return (organisation, await SignInAsync(factory, organisation.Admin.Email, Password));
    }

    /// <summary>
    /// Adds a user with a permanent password straight into the database (user management arrives in a
    /// later feature) and signs them in.
    /// </summary>
    public static async Task<SignedIn> AddSignedInUserAsync(TestApiFactory factory, Guid organisationId, Role role)
    {
        String email = $"{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@acme-homes.test";
        PasswordHashing hashing = factory.Services.GetRequiredService<PasswordHashing>();
        DateTime now = factory.Time.GetUtcNow().UtcDateTime;

        await Users(factory).InsertOneAsync(new UserDocument
        {
            Id = Guid.NewGuid(),
            OrganisationId = organisationId,
            Name = $"Test {role}",
            Email = email,
            Role = role,
            State = UserState.Active,
            PasswordHash = hashing.Hash(Password),
            SecurityStamp = SecurityStamp.New(),
            CreatedAt = now,
            UpdatedAt = now,
        });

        return await SignInAsync(factory, email, Password);
    }

    public static IMongoCollection<UserDocument> Users(TestApiFactory factory) =>
        factory.Services.GetRequiredService<IMongoDatabase>().GetCollection<UserDocument>(Collections.Users);

    public static IMongoCollection<AuditEventDocument> AuditEvents(TestApiFactory factory) =>
        factory.Services.GetRequiredService<IMongoDatabase>().GetCollection<AuditEventDocument>(Collections.AuditEvents);

    public static async Task<ErrorDetail> ErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Error;
}
