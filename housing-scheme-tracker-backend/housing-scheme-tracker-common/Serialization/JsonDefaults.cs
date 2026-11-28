using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Common.Serialization;

/// <summary>
/// API JSON conventions (FSD §10.1, TSD §7.1): camelCase names, enums as upper snake case
/// (<c>ON_SITE</c>, <c>ADMIN</c>).
/// </summary>
public static class JsonDefaults
{
    public static void Apply(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper, allowIntegerValues: false));
    }
}

/// <summary>
/// Writes money as a decimal string with 2 places (<c>"150000.00"</c>), so no precision is lost
/// (FSD §10.1). Reads a string or a number. Apply with <c>[JsonConverter(typeof(MoneyJsonConverter))]</c>.
/// </summary>
public sealed class MoneyJsonConverter : DecimalStringConverter
{
    public MoneyJsonConverter() : base("0.00") { }
}

/// <summary>Writes a percentage as a decimal string with 4 places (<c>"45.0000"</c>) (FSD §10.1).</summary>
public sealed class PercentJsonConverter : DecimalStringConverter
{
    public PercentJsonConverter() : base("0.0000") { }
}

public abstract class DecimalStringConverter(String format) : JsonConverter<Decimal>
{
    public override Decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetDecimal();
        }

        if (reader.TokenType == JsonTokenType.String
            && Decimal.TryParse(reader.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out Decimal value))
        {
            return value;
        }

        throw new JsonException("Expected a decimal number, as a number or a string.");
    }

    public override void Write(Utf8JsonWriter writer, Decimal value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString(format, CultureInfo.InvariantCulture));
    }
}
