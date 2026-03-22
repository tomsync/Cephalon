namespace Cephalon.Core.Models.Settings;

public enum DatabaseProviderKind
{
    Unknown,
    InMemory,
    PostgreSql,
    MySql,
    Oracle,
    SqlServer,
    Sqlite,
    CosmosDb,
    MongoDb
}

public sealed class DatabaseConnectionSettings
{
    public DatabaseProviderKind Provider { get; set; } = DatabaseProviderKind.PostgreSql;
    public string ConnectionStringName { get; set; } = "DefaultConnection";
    public string? DatabaseName { get; set; }
}
