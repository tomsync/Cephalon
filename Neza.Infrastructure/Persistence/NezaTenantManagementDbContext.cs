using Cephalon.Core.Infrastructures;
using Microsoft.EntityFrameworkCore;

namespace Neza.Infrastructure.Persistence;

public sealed class NezaTenantManagementDbContext : WriteDbContext
{
    public NezaTenantManagementDbContext(DbContextOptions<NezaTenantManagementDbContext> options)
        : base(options, recordRules: null, abacContext: SystemAbacContext.Instance)
    {
    }
}
