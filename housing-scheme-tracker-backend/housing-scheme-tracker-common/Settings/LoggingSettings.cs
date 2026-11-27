namespace Common.Settings;

/// <summary>
/// Serilog file sink settings (TSD §6.2, §8.4).
/// </summary>
public sealed class LoggingSettings
{
    public const String SectionName = "Logging";

    /// <summary>Path of the rolling log file. Serilog inserts the date before the extension.</summary>
    public String FilePath { get; set; } = "/logs/api-.json";

    public Int32 FileSizeLimitMb { get; set; } = 20;

    public Int32 RetainedFileCount { get; set; } = 10;
}
