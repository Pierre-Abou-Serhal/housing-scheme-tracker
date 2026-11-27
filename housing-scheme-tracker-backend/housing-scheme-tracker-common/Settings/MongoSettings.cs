namespace Common.Settings;

/// <summary>
/// MongoDB settings (TSD §8.4). The connection string itself is read from
/// <c>ConnectionStrings:Mongo</c>; this section holds everything else.
/// </summary>
public sealed class MongoSettings
{
    public const String SectionName = "Mongo";

    public const String ConnectionStringName = "Mongo";

    public String Database { get; set; } = "hst";

    /// <summary>How long the driver waits for a usable server before failing a call.</summary>
    public Int32 ServerSelectionTimeoutSeconds { get; set; } = 5;
}
