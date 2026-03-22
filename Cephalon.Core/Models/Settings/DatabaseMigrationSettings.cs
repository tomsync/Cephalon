namespace Cephalon.Core.Models.Settings;

public sealed class DatabaseMigrationSettings
{
    public const string SectionName = "DatabaseMigrations";

    public bool ApplyOnStartup { get; set; }
    public bool ExitAfterApply { get; set; } = true;
    public List<string> Targets { get; set; } = [];
    public bool IncludeWriteDatabase { get; set; } = true;
    public bool IncludeReadDatabase { get; set; } = true;
    public bool IncludeOutboxDatabase { get; set; } = true;
}
