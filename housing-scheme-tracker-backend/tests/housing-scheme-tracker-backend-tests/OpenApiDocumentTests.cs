using System.Text.Json;
using System.Text.Json.Nodes;
using Shouldly;

namespace housing_scheme_tracker_backend_tests;

/// <summary>
/// Keeps the frontend's copy of the OpenAPI document (<c>housing-scheme-tracker-frontend/openapi/v1.json</c>)
/// the same as the API's. The frontend generates <c>api.generated.ts</c> from that copy, and the release
/// workflow checks the generated file is up to date (TSD §2.3, §9.2). Together the two checks mean the
/// frontend's API types always match the API.
/// </summary>
/// <remarks>
/// After changing the API, refresh the copy by running this test with <c>UPDATE_OPENAPI=1</c>, then run
/// <c>npm run gen:api</c> in the frontend, and commit both files.
/// </remarks>
[Collection(ApiCollection.Name)]
public sealed class OpenApiDocumentTests(TestApiFactory factory)
{
    private const String RelativePath = "housing-scheme-tracker-frontend/openapi/v1.json";

    [Fact]
    public async Task The_frontends_copy_of_the_openapi_document_is_up_to_date()
    {
        using HttpClient client = factory.CreateClient();
        String served = Normalise(await client.GetStringAsync("/api/docs/v1/swagger.json"));
        String path = Path.Combine(RepositoryRoot(), RelativePath);

        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, served);
            return;
        }

        File.Exists(path).ShouldBeTrue($"{RelativePath} is missing. Run the backend tests with UPDATE_OPENAPI=1.");
        Normalise(await File.ReadAllTextAsync(path)).ShouldBe(
            served,
            $"{RelativePath} is out of date. Run the backend tests with UPDATE_OPENAPI=1, then `npm run gen:api`, and commit both files.");
    }

    /// <summary>
    /// Indented JSON with LF line endings and a final newline, so the file is the same on every OS. Line
    /// endings inside text are made LF too: Swashbuckle joins the lines of XML comments with the operating
    /// system's line ending, so descriptions would otherwise differ between Windows and Linux.
    /// </summary>
    private static String Normalise(String json) =>
        JsonNode.Parse(json)!.ToJsonString(new JsonSerializerOptions { WriteIndented = true })
            .ReplaceLineEndings("\n")
            .Replace(@"\r\n", @"\n", StringComparison.Ordinal) + "\n";

    private static String RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "housing-scheme-tracker-frontend")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("The repository root (with housing-scheme-tracker-frontend) was not found.");
    }
}
