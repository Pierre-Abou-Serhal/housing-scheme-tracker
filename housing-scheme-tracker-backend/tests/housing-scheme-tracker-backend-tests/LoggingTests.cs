using System.Net.Http.Json;
using housing_scheme_tracker_backend.Middleware;
using Shouldly;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class LoggingTests(TestApiFactory factory)
{
    [Fact]
    public async Task Log_file_is_readable_text_with_the_trace_id_on_each_entry()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/api/v1/logging-test-text");
        String traceId = response.Headers.GetValues("X-Trace-Id").Single().Split('-')[1];

        String logs = await factory.WaitForLogsContainingAsync("HTTP GET /api/v1/logging-test-text responded");

        logs.ShouldNotStartWith("{");
        logs.ShouldContain($"[INF] [{traceId}]");

        // Signed-out callers get 401 for any API address, so they cannot probe which routes exist.
        logs.ShouldContain("HTTP GET /api/v1/logging-test-text responded 401");
    }

    [Fact]
    public async Task Payload_logging_records_the_body_and_masks_passwords()
    {
        const String secret = "Sup3r-Secret-Value!";
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/logging-test-payload",
            new { email = "sam@acme-homes.co.uk", password = secret, nested = new { newPassword = secret } });

        String logs = await factory.WaitForLogsContainingAsync("HTTP POST /api/v1/logging-test-payload responded");

        logs.ShouldContain("\"email\": \"sam@acme-homes.co.uk\"");
        logs.ShouldContain($"\"password\": \"{PayloadRedactor.Mask}\"");
        logs.ShouldNotContain(secret);
    }
}
