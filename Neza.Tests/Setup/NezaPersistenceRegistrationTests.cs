using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Persistence;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Neza.Infrastructure;
using Neza.Infrastructure.Persistence;

namespace Neza.Tests.Setup;

public sealed class NezaPersistenceRegistrationTests
{
    [Fact]
    public void AddNezaInfrastructure_WithConfiguration_ShouldRegisterRuntimeAndMigrationServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:WriteDb"] = "Data Source=:memory:",
                ["ConnectionStrings:ReadDb"] = "Data Source=:memory:",
                ["ConnectionStrings:OutboxDb"] = "Data Source=:memory:",
                ["ConnectionStrings:HistoryDb"] = "Data Source=:memory:",
                ["RecordHistory:Enabled"] = "true",
                ["Databases:Write:Provider"] = "Sqlite",
                ["Databases:Write:ConnectionStringName"] = "WriteDb",
                ["Databases:Read:Provider"] = "Sqlite",
                ["Databases:Read:ConnectionStringName"] = "ReadDb",
                ["Databases:Outbox:Provider"] = "Sqlite",
                ["Databases:Outbox:ConnectionStringName"] = "OutboxDb",
                ["Databases:History:Provider"] = "Sqlite",
                ["Databases:History:ConnectionStringName"] = "HistoryDb"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        services.AddHttpContextAccessor();
        services.AddAuthentication();
        services.AddAuthorization();

        services.AddNezaInfrastructure(configuration, "Neza.Api");

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<WriteDbContext>().Should().BeOfType<NezaWriteDbContext>();
        scope.ServiceProvider.GetRequiredService<ReadDbContext>().Should().BeOfType<NezaReadDbContext>();
        scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Should().BeOfType<NezaOutboxDbContext>();
        scope.ServiceProvider.GetRequiredService<RecordHistoryDbContext>().Should().BeOfType<NezaHistoryDbContext>();
        scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>().Should().NotBeNull();
        scope.ServiceProvider.GetServices<IDatabaseMigrationTarget>().Select(target => target.Name)
            .Should()
            .BeEquivalentTo(["write", "read", "outbox", "history"]);
        scope.ServiceProvider.GetServices<ITenantDataMigrationTarget>().Select(target => target.DatabaseRole)
            .Should()
            .BeEquivalentTo(["write", "read", "outbox"]);
    }

    [Fact]
    public void AddNezaInfrastructure_ShouldDisableRetriesForWriteDatabase_WhenWriteRuntimeOverrideIsConfigured()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:WriteDb"] = "Host=localhost;Database=write_db;Username=postgres;Password=postgres",
                ["ConnectionStrings:ReadDb"] = "Host=localhost;Database=read_db;Username=postgres;Password=postgres",
                ["ConnectionStrings:OutboxDb"] = "Host=localhost;Database=outbox_db;Username=postgres;Password=postgres",
                ["ConnectionStrings:HistoryDb"] = "Host=localhost;Database=history_db;Username=postgres;Password=postgres",
                ["RecordHistory:Enabled"] = "true",
                ["Databases:Runtime:EnableRetryOnFailure"] = "true",
                ["Databases:Write:Provider"] = "PostgreSql",
                ["Databases:Write:ConnectionStringName"] = "WriteDb",
                ["Databases:Write:Runtime:EnableRetryOnFailure"] = "false",
                ["Databases:Read:Provider"] = "PostgreSql",
                ["Databases:Read:ConnectionStringName"] = "ReadDb",
                ["Databases:Outbox:Provider"] = "PostgreSql",
                ["Databases:Outbox:ConnectionStringName"] = "OutboxDb",
                ["Databases:History:Provider"] = "PostgreSql",
                ["Databases:History:ConnectionStringName"] = "HistoryDb"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        services.AddHttpContextAccessor();
        services.AddAuthentication();
        services.AddAuthorization();

        services.AddNezaInfrastructure(configuration, "Neza.Api");

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var writeDb = scope.ServiceProvider.GetRequiredService<WriteDbContext>();
        var readDb = scope.ServiceProvider.GetRequiredService<ReadDbContext>();

        writeDb.Database.CreateExecutionStrategy().RetriesOnFailure.Should().BeFalse();
        readDb.Database.CreateExecutionStrategy().RetriesOnFailure.Should().BeTrue();
    }
}
