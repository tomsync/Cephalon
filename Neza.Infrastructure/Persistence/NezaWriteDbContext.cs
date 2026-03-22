using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Neza.Infrastructure.Persistence;

public sealed class NezaWriteDbContext : WriteDbContext
{
    public NezaWriteDbContext(
        DbContextOptions<NezaWriteDbContext> options,
        IEnumerable<IRecordRule>? recordRules = null,
        IAbacContext? abacContext = null,
        IRecordHistoryDispatcher? recordHistoryDispatcher = null,
        ITenantContextAccessor? tenantContextAccessor = null,
        IOptions<MultiTenancySettings>? multiTenancyOptions = null)
        : base(options, recordRules, abacContext, recordHistoryDispatcher, tenantContextAccessor, multiTenancyOptions?.Value)
    {
    }
}
