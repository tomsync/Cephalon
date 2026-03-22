namespace Cephalon.Core.Models.Settings;

public sealed class DatabaseRuntimeSettings
{
    public const string SectionName = "Databases:Runtime";

    public bool EnableDetailedErrors { get; set; }
    public bool EnableSensitiveDataLogging { get; set; }
    public bool EnableRetryOnFailure { get; set; } = true;
    public int MaxRetryCount { get; set; } = 5;
    public int MaxRetryDelaySeconds { get; set; } = 10;
    public int CommandTimeoutSeconds { get; set; } = 30;
    public int MaxBatchSize { get; set; } = 128;
}
