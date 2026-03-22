using Microsoft.EntityFrameworkCore;
using Neza.Infrastructure.Persistence;

namespace Neza.Api.DesignTime;

public sealed class NezaHistoryDbContextFactory : DesignTimeDbContextFactoryBase<NezaHistoryDbContext>
{
    protected override string SettingsSectionPath => "Databases:History";
    protected override string DefaultConnectionStringName => "HistoryDb";

    protected override NezaHistoryDbContext CreateContext(DbContextOptions<NezaHistoryDbContext> options)
        => new(options);
}
