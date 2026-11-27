using System.Text.Json;
using System.Text.Json.Nodes;

namespace housing_scheme_tracker_backend.Middleware;

/// <summary>
/// Makes request and response bodies safe and readable for the log: secrets are masked
/// (TSD §5.7) and JSON is indented.
/// </summary>
public static class PayloadRedactor
{
    public const String Mask = "***";

    /// <summary>JSON property names whose values are never written to the log (compared ignoring case).</summary>
    private static readonly HashSet<String> SensitiveNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "password",
        "currentPassword",
        "newPassword",
        "temporaryPassword",
        "passwordHash",
        "csrfToken",
        "securityStamp",
        "apiKey",
        "token",
        "authorization",
    };

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    /// <summary>
    /// Returns the body ready for the log: JSON is masked and indented; other text is returned as is.
    /// If JSON cannot be parsed (for example because it was cut at the size limit), it is not logged,
    /// because secrets could not be masked reliably.
    /// </summary>
    public static String Format(String body, Boolean isJson, Boolean truncated)
    {
        if (body.Length == 0)
        {
            return "(empty)";
        }

        if (!isJson)
        {
            return truncated ? body + Environment.NewLine + "… (truncated)" : body;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            return truncated
                ? "(JSON body larger than the logging limit; not logged)"
                : "(invalid JSON body; not logged)";
        }

        MaskSensitiveValues(node);

        return node?.ToJsonString(IndentedJson) ?? "null";
    }

    private static void MaskSensitiveValues(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (String name in jsonObject.Select(property => property.Key).ToList())
                {
                    if (SensitiveNames.Contains(name))
                    {
                        jsonObject[name] = Mask;
                    }
                    else
                    {
                        MaskSensitiveValues(jsonObject[name]);
                    }
                }

                break;

            case JsonArray jsonArray:
                foreach (JsonNode? item in jsonArray)
                {
                    MaskSensitiveValues(item);
                }

                break;
        }
    }
}
