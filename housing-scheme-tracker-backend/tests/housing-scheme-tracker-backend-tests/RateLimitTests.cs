using System.Net;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

/// <summary>A separate API with a low sign-in limit, so other tests are never rate limited.</summary>
public sealed class RateLimitedApiFactory : TestApiFactory
{
    protected override Int32 SignInPerMinute => 3;
}

public sealed class RateLimitTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    [Fact]
    public async Task Sign_in_attempts_are_limited_per_minute()
    {
        using HttpClient client = factory.CreateClient();

        for (Int32 attempt = 1; attempt <= 3; attempt++)
        {
            (await SignInRawAsync(client, "nobody@nowhere.test", "wrong")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using HttpResponseMessage limited = await SignInRawAsync(client, "nobody@nowhere.test", "wrong");

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await ErrorAsync(limited)).Code.ShouldBe("TOO_MANY_REQUESTS");
    }
}
