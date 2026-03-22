namespace Cephalon.Core.Models.Settings;

public sealed class MultiTenancySettings
{
    public const string SectionName = "MultiTenancy";

    public bool Enabled { get; set; }
    public bool ResolveFromHost { get; set; } = true;
    public bool RejectUnknownHosts { get; set; }
    public bool AutoMigrateDedicatedDatabasesOnSwitch { get; set; } = true;
    public bool ApplyDedicatedDatabaseMigrationsOnStartup { get; set; } = true;
    public int CacheTtlSeconds { get; set; } = 300;
    public string[] ControlPlaneHosts { get; set; } = [];
    public string[] SystemBaseDomains { get; set; } = [];
}
