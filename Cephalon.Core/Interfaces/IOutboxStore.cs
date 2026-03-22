using Cephalon.Core.Contracts;

namespace Cephalon.Core.Interfaces;

public interface IOutboxStore
{
    OutboxCommitMode CommitMode { get; }
    Task EnqueueAsync(IEnumerable<OutboxEnvelope> envelopes, CancellationToken ct);
    Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct);
    Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct);
    Task MarkFailedAsync(IEnumerable<OutboxFailure> failed, CancellationToken ct);
}
