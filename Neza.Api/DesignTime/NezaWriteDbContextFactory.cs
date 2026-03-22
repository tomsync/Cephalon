using Microsoft.EntityFrameworkCore;
using Neza.Infrastructure.Persistence;

namespace Neza.Api.DesignTime;

public sealed class NezaWriteDbContextFactory : DesignTimeDbContextFactoryBase<NezaWriteDbContext>
{
    protected override string SettingsSectionPath => "Databases:Write";
    protected override string DefaultConnectionStringName => "WriteDb";

    protected override NezaWriteDbContext CreateContext(DbContextOptions<NezaWriteDbContext> options)
        => new(options);
}
