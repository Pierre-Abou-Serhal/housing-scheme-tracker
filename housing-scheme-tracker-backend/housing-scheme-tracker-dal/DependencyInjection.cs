using Common.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal;

public static class DependencyInjection
{
    private static readonly Lazy<Boolean> MappingRegistered = new(RegisterMapping);

    /// <summary>
    /// Registers the MongoDB client, database and <see cref="Dal"/>.
    /// </summary>
    public static IServiceCollection AddDal(this IServiceCollection services, IConfiguration configuration)
    {
        _ = MappingRegistered.Value;

        services.Configure<MongoSettings>(configuration.GetSection(MongoSettings.SectionName));

        MongoSettings mongoSettings =
            configuration.GetSection(MongoSettings.SectionName).Get<MongoSettings>() ?? new MongoSettings();

        String connectionString =
            configuration.GetConnectionString(MongoSettings.ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{MongoSettings.ConnectionStringName}' is not configured.");

        services.AddSingleton<IMongoClient>(_ =>
        {
            MongoClientSettings clientSettings = MongoClientSettings.FromConnectionString(connectionString);

            // A save is only confirmed once it is on disk (TSD §4.1, BRD NFR-8).
            clientSettings.WriteConcern = WriteConcern.WMajority.With(journal: true);
            clientSettings.ServerSelectionTimeout =
                TimeSpan.FromSeconds(mongoSettings.ServerSelectionTimeoutSeconds);

            return new MongoClient(clientSettings);
        });

        services.AddSingleton(provider =>
            provider.GetRequiredService<IMongoClient>().GetDatabase(mongoSettings.Database));

        services.AddSingleton<Dal>();

        return services;
    }

    /// <summary>
    /// Driver-wide conventions (TSD §4.1): camelCase field names, enums as strings,
    /// UUIDs in the standard binary form, decimals as Decimal128, unknown fields ignored.
    /// </summary>
    private static Boolean RegisterMapping()
    {
        ConventionPack conventions =
        [
            new CamelCaseElementNameConvention(),
            new EnumRepresentationConvention(BsonType.String),
            new IgnoreExtraElementsConvention(true),
        ];

        ConventionRegistry.Register("housing-scheme-tracker", conventions, _ => true);

        BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));
        BsonSerializer.TryRegisterSerializer(new DecimalSerializer(BsonType.Decimal128));

        return true;
    }
}
