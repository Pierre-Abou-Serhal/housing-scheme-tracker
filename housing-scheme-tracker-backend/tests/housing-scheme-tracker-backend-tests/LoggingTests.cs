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

        String logs = await WaitForLogsContainingAsync("/api/v1/logging-test-text");

        logs.ShouldNotStartWith("{");
        logs.ShouldContain($"[INF] [{traceId}]");
        logs.ShouldContain("HTTP GET /api/v1/logging-test-text responded 404");
    }

    [Fact]
    public async Task Payload_logging_records_the_body_and_masks_passwords()
    {
        const String secret = "Sup3r-Secret-Value!";
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/logging-test-payload",
            new { email = "sam@acme-homes.co.uk", password = secret, nested = new { newPassword = secret } });

        String logs = await WaitForLogsContainingAsync("/api/v1/logging-test-payload request body");

        logs.ShouldContain("\"email\": \"sam@acme-homes.co.uk\"");
        logs.ShouldContain($"\"password\": \"{PayloadRedactor.Mask}\"");
        logs.ShouldNotContain(secret);
    }

    private async Task<String> WaitForLogsContainingAsync(String text)
    {
        // The request-completion entry is written just after the response is sent.
        for (Int32 attempt = 0; attempt < 50; attempt++)
        {
            String logs = factory.ReadLogs();
            if (logs.Contains(text, StringComparison.Ordinal))
            {
                return logs;
            }

            await Task.Delay(100);
        }

        return factory.ReadLogs();
    }
}
