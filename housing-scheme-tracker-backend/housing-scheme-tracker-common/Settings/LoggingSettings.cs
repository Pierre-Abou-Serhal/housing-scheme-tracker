namespace Common.Settings;

/// <summary>
/// Serilog settings (TSD §6.2, §8.4).
/// </summary>
public sealed class LoggingSettings
{
    public const String SectionName = "Logging";

    /// <summary>Path of the rolling text log file. Serilog inserts the date before the extension.</summary>
    public String FilePath { get; set; } = "/logs/api-.log";

    public Int32 FileSizeLimitMb { get; set; } = 20;

    public Int32 RetainedFileCount { get; set; } = 10;

    /// <summary>
    /// When <c>true</c>, the bodies of API requests and responses are logged, with passwords,
    /// tokens and other secrets masked. Off by default: turn on only to investigate a problem.
    /// </summary>
    public Boolean LogPayloads { get; set; }

    /// <summary>Largest part of each body that is logged when <see cref="LogPayloads"/> is on.</summary>
    public Int32 PayloadMaxBytes { get; set; } = 16 * 1024;
}
