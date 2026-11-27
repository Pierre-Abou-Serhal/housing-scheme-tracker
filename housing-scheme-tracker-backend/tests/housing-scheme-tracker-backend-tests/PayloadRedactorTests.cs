using housing_scheme_tracker_backend.Middleware;
using Shouldly;

namespace housing_scheme_tracker_backend_tests;

public sealed class PayloadRedactorTests
{
    [Fact]
    public void Masks_secret_fields_at_any_depth_ignoring_case()
    {
        const String body = """
            {"email":"a@b.com","Password":"x1","user":{"temporaryPassword":"x2"},"items":[{"csrfToken":"x3"}]}
            """;

        String result = PayloadRedactor.Format(body, isJson: true, truncated: false);

        result.ShouldContain("\"email\": \"a@b.com\"");
        result.ShouldNotContain("x1");
        result.ShouldNotContain("x2");
        result.ShouldNotContain("x3");
    }

    [Fact]
    public void Indents_json_for_readability()
    {
        String result = PayloadRedactor.Format("""{"a":1}""", isJson: true, truncated: false);

        result.ShouldContain(Environment.NewLine);
    }

    [Fact]
    public void Does_not_log_json_that_cannot_be_parsed()
    {
        String result = PayloadRedactor.Format("""{"password":"abc""", isJson: true, truncated: true);

        result.ShouldNotContain("abc");
        result.ShouldContain("not logged");
    }

    [Fact]
    public void Returns_text_as_is_and_marks_truncation()
    {
        PayloadRedactor.Format("name,town", isJson: false, truncated: true).ShouldContain("(truncated)");
        PayloadRedactor.Format(String.Empty, isJson: false, truncated: false).ShouldBe("(empty)");
    }
}
