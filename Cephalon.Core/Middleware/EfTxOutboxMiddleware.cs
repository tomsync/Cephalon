using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Text.Json;
using Wolverine;

namespace Cephalon.Core.Middleware;

public sealed class EfTxOutboxMiddleware
{
    public static async Task<TransactionExecutionState> BeforeAsync(
        Envelope envelope,
        IServiceProvider services,
        IMessageTransactionSettingsResolver settingsResolver,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(envelope.Message);

        var settings = settingsResolver.Resolve(envelope.Message);
        var writeDb = services.GetRequiredService<WriteDbContext>();
        var transaction = await writeDb.Database.BeginTransactionAsync(settings.IsolationLevel, ct);

        return new TransactionExecutionState(writeDb, transaction, settings.UseOutbox);
    }

    public static async Task AfterAsync(
        TransactionExecutionState state,
        IOutboxCollector collector,
        IServiceProvider services,
        Envelope envelope,
        CancellationToken ct)
    {
        await state.WriteDb.SaveChangesAsync(ct);

        var deferredOutbox = await PersistOutboxAsync(
            state.ForceOutbox,
            state.WriteDb,
            collector,
            services,
            envelope,
            ct);

        await state.Transaction.CommitAsync(ct);
        state.IsCompleted = true;

        if (deferredOutbox.Count == 0)
            return;

        var outboxStore = services.GetRequiredService<IOutboxStore>();
        var outboxOptions = services.GetRequiredService<IOptions<OutboxOptions>>().Value;
        var logger = services.GetRequiredService<ILogger<EfTxOutboxMiddleware>>();

        try
        {
            await outboxStore.EnqueueAsync(deferredOutbox, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Unable to persist {Count} outbox message(s) after the write transaction committed.",
                deferredOutbox.Count);

            if (outboxOptions.ThrowOnPostCommitFailure)
                throw;
        }
    }

    public static async Task FinallyAsync(
        TransactionExecutionState state,
        IOutboxCollector collector,
        CancellationToken ct)
    {
        try
        {
            if (!state.IsCompleted)
            {
                collector.DequeueAll();
                state.WriteDb.ChangeTracker.Clear();
                await state.Transaction.RollbackAsync(ct);
            }
        }
        finally
        {
            await state.Transaction.DisposeAsync();
        }
    }

    private static async Task<IReadOnlyList<OutboxEnvelope>> PersistOutboxAsync(
        bool forceOutbox,
        WriteDbContext writeDb,
        IOutboxCollector collector,
        IServiceProvider services,
        Envelope envelope,
        CancellationToken ct)
    {
        var pending = collector.DequeueAll();
        if (pending.Count == 0)
            return Array.Empty<OutboxEnvelope>();

        var outboxOptions = services.GetRequiredService<IOptions<OutboxOptions>>().Value;
        var outboxStore = services.GetService<IOutboxStore>();
        if (!outboxOptions.Enabled || outboxStore is null)
            return Array.Empty<OutboxEnvelope>();

        var selected = forceOutbox
            ? pending
            : pending.Where(message => message is IOutboxMessage).ToArray();

        if (selected.Count == 0)
            return Array.Empty<OutboxEnvelope>();

        var httpContextAccessor = services.GetRequiredService<IHttpContextAccessor>();
        var tenantContextAccessor = services.GetService<ITenantContextAccessor>();
        var httpContext = httpContextAccessor.HttpContext;
        var tenantId = envelope.Headers.TryGetValue("tenant-id", out var tenantHeader)
            ? tenantHeader
            : httpContext?.Request.Headers["tenant-id"].FirstOrDefault()
                ?? tenantContextAccessor?.Current.tenant_id?.ToString();
        var correlationId = !string.IsNullOrWhiteSpace(envelope.CorrelationId)
            ? envelope.CorrelationId
            : Activity.Current?.TraceId.ToString() ?? httpContext?.TraceIdentifier;

        var envelopes = selected.Select(message => new OutboxEnvelope(
            Id: GuidGenerator.NewGuid(),
            OccurredAt: DateTimeOffset.UtcNow,
            Type: message.GetType().FullName ?? message.GetType().Name,
            Payload: JsonSerializer.Serialize(message),
            CorrelationId: correlationId,
            TenantId: tenantId)).ToArray();

        if (outboxStore.CommitMode == OutboxCommitMode.WithinWriteTransaction)
        {
            await outboxStore.EnqueueAsync(envelopes, ct);
            await writeDb.SaveChangesAsync(ct);
            return Array.Empty<OutboxEnvelope>();
        }

        return envelopes;
    }

    public sealed class TransactionExecutionState(
        WriteDbContext writeDb,
        IDbContextTransaction transaction,
        bool forceOutbox)
    {
        public WriteDbContext WriteDb { get; } = writeDb;
        public IDbContextTransaction Transaction { get; } = transaction;
        public bool ForceOutbox { get; } = forceOutbox;
        public bool IsCompleted { get; set; }
    }
}
