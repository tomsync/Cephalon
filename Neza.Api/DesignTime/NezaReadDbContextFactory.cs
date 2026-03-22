using Microsoft.EntityFrameworkCore;
using Neza.Infrastructure.Persistence;

namespace Neza.Api.DesignTime;

public sealed class NezaReadDbContextFactory : DesignTimeDbContextFactoryBase<NezaReadDbContext>
{
    protected override string SettingsSectionPath => "Databases:Read";
    protected override string DefaultConnectionStringName => "ReadDb";

    protected override NezaReadDbContext CreateContext(DbContextOptions<NezaReadDbContext> options)
        => new(options);
}
