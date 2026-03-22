namespace Cephalon.Core.Models.Settings;

public sealed class DatabaseRuntimeSettingsOverrides
{
    public bool? EnableDetailedErrors { get; set; }
    public bool? EnableSensitiveDataLogging { get; set; }
    public bool? EnableRetryOnFailure { get; set; }
    public int? MaxRetryCount { get; set; }
    public int? MaxRetryDelaySeconds { get; set; }
    public int? CommandTimeoutSeconds { get; set; }
    public int? MaxBatchSize { get; set; }
}
