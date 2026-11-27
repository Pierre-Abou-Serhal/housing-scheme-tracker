using System.Net;
using System.Net.Http.Json;
using Shouldly;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class HealthEndpointsTests(TestApiFactory factory)
{
    private sealed record HealthBody(String Status, Dictionary<String, String> Checks);

    [Fact]
    public async Task Live_returns_200_with_a_trace_id()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/health/live");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues("X-Trace-Id").Single().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Ready_reports_mongo_healthy_when_the_database_is_reachable()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/health/ready");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        HealthBody? body = await response.Content.ReadFromJsonAsync<HealthBody>();
        body.ShouldNotBeNull();
        body.Status.ShouldBe("Healthy");
        body.Checks["mongo"].ShouldBe("Healthy");
    }

    [Fact]
    public async Task Trace_id_continues_an_incoming_traceparent()
    {
        const String traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        using HttpClient client = factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, "/health/live");
        request.Headers.Add("traceparent", $"00-{traceId}-00f067aa0ba902b7-01");

        using HttpResponseMessage response = await client.SendAsync(request);

        response.Headers.GetValues("X-Trace-Id").Single().ShouldContain(traceId);
    }

    [Fact]
    public async Task Swagger_ui_is_served_under_api_docs()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage page = await client.GetAsync("/api/docs/index.html");
        using HttpResponseMessage document = await client.GetAsync("/api/docs/v1/swagger.json");

        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        document.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
