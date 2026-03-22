using Microsoft.EntityFrameworkCore;
using Neza.Infrastructure.Persistence;

namespace Neza.Api.DesignTime;

public sealed class NezaOutboxDbContextFactory : DesignTimeDbContextFactoryBase<NezaOutboxDbContext>
{
    protected override string SettingsSectionPath => "Databases:Outbox";
    protected override string DefaultConnectionStringName => "OutboxDb";

    protected override NezaOutboxDbContext CreateContext(DbContextOptions<NezaOutboxDbContext> options)
        => new(options);
}
