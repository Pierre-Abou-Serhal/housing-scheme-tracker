using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;

namespace housing_scheme_tracker_dal.Documents;

/// <summary>
/// Stores enum members as upper snake case strings, for example <c>ON_SITE</c> or <c>USER_ADDED</c>
/// (TSD §4.1), matching the API. Text keeps the data readable and safe if enum order changes.
/// </summary>
public sealed class UpperSnakeEnumConvention() : ConventionBase("UpperSnakeEnum"), IMemberMapConvention
{
    public void Apply(BsonMemberMap memberMap)
    {
        Type type = memberMap.MemberType;
        Type? nullableOf = Nullable.GetUnderlyingType(type);

        if (type.IsEnum)
        {
            memberMap.SetSerializer(CreateSerializer(type));
        }
        else if (nullableOf is { IsEnum: true })
        {
            IBsonSerializer inner = CreateSerializer(nullableOf);
            Type nullableSerializer = typeof(NullableSerializer<>).MakeGenericType(nullableOf);
            memberMap.SetSerializer((IBsonSerializer)Activator.CreateInstance(nullableSerializer, inner)!);
        }
    }

    private static IBsonSerializer CreateSerializer(Type enumType) =>
        (IBsonSerializer)Activator.CreateInstance(typeof(UpperSnakeEnumSerializer<>).MakeGenericType(enumType))!;
}

public sealed class UpperSnakeEnumSerializer<TEnum> : SerializerBase<TEnum>
    where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, String> ToText =
        Enum.GetValues<TEnum>().ToDictionary(value => value, value => JsonNamingPolicy.SnakeCaseUpper.ConvertName(value.ToString()));

    private static readonly Dictionary<String, TEnum> FromText =
        ToText.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    public override TEnum Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
    {
        String text = context.Reader.ReadString();
        return FromText.TryGetValue(text, out TEnum value)
            ? value
            : throw new FormatException($"'{text}' is not a valid {typeof(TEnum).Name}.");
    }

    public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, TEnum value) =>
        context.Writer.WriteString(ToText[value]);

    /// <summary>The stored text for <paramref name="value"/>, for use in filters and aggregations.</summary>
    public static String Text(TEnum value) => ToText[value];

    /// <summary>The value for stored text, for reading aggregation results.</summary>
    public static TEnum Parse(String text) => FromText[text];
}
