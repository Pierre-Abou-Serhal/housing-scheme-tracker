using Common.Settings;
using housing_scheme_tracker_dal.DataProtection;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Indexes;
using housing_scheme_tracker_dal.Migrations;
using housing_scheme_tracker_dal.Stores;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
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
    /// Registers the MongoDB client and database, <see cref="Dal"/>, the stores, index creation,
    /// migrations and Data Protection key storage.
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
        services.AddSingleton<OrganisationStore>();
        services.AddSingleton<UserStore>();
        services.AddSingleton<AuditEventStore>();
        services.AddSingleton<SchemeStore>();

        services.AddSingleton<IndexInitializer>();
        services.AddSingleton<MigrationRunner>();
        services.AddHostedService<DatabaseInitializer>();

        // Data Protection keys (cookie and CSRF token encryption) are kept in MongoDB.
        services.AddSingleton<MongoXmlRepository>();
        services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(provider =>
            new ConfigureOptions<KeyManagementOptions>(options =>
                options.XmlRepository = provider.GetRequiredService<MongoXmlRepository>()));

        return services;
    }

    /// <summary>
    /// Driver-wide conventions (TSD §4.1): camelCase field names, enums as upper snake case text,
    /// UUIDs in the standard binary form, decimals as Decimal128, unknown fields ignored.
    /// </summary>
    private static Boolean RegisterMapping()
    {
        ConventionPack conventions =
        [
            new CamelCaseElementNameConvention(),
            new UpperSnakeEnumConvention(),
            new IgnoreExtraElementsConvention(true),
        ];

        ConventionRegistry.Register("housing-scheme-tracker", conventions, _ => true);

        BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));
        BsonSerializer.TryRegisterSerializer(new DecimalSerializer(BsonType.Decimal128));

        return true;
    }
}
