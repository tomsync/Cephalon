using Cephalon.Core.Contracts;
using Cephalon.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cephalon.Core.Infrastructures;

internal sealed class RecordHistoryPartitioningHostedService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<RecordHistoryOptions> _recordHistoryOptions;
    private readonly ILogger<RecordHistoryPartitioningHostedService> _logger;

    public RecordHistoryPartitioningHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<RecordHistoryOptions> recordHistoryOptions,
        ILogger<RecordHistoryPartitioningHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _recordHistoryOptions = recordHistoryOptions;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var options = _recordHistoryOptions.Value;
        if (!options.Enabled || !options.Partitioning.Enabled)
            return;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetService<RecordHistoryDbContext>();
        if (dbContext is null)
            return;

        var provider = CephalonDbContextBase<RecordHistoryDbContext>.ResolveDatabaseProvider(dbContext.Database.ProviderName);
        var commands = RecordHistoryPartitioningSql.BuildEnsurePartitionScripts(provider, options.Partitioning, DateTimeOffset.UtcNow);
        if (commands.Count == 0)
        {
            _logger.LogDebug(
                "Record history partition maintenance skipped for provider {Provider}.",
                provider);
            return;
        }

        foreach (var command in commands)
        {
            await dbContext.Database.ExecuteSqlRawAsync(command, cancellationToken);
        }

        _logger.LogInformation(
            "Record history partition maintenance completed for provider {Provider}. Executed {CommandCount} command(s).",
            provider,
            commands.Count);
    }

    public Task StopAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;
}
