namespace Cephalon.Core.Models.Settings;

public sealed class ServiceRuntimeSettings
{
    public const string SectionName = "ServiceRuntime";

    public bool EnableManagementEndpoints { get; set; } = true;
    public string LivenessPath { get; set; } = "/health/live";
    public string ReadinessPath { get; set; } = "/health/ready";
    public int ShutdownTimeoutSeconds { get; set; } = 30;
    public int OutboxHeartbeatTimeoutSeconds { get; set; } = 30;
    public string? InstanceId { get; set; }
}
