using Cephalon.Core.Contracts;

namespace Cephalon.Core.Interfaces;

public interface IOutboxBatchLease : IAsyncDisposable
{
    IReadOnlyList<OutboxEnvelope> Messages { get; }
    Task CompleteAsync(IEnumerable<OutboxEnvelope> processed, IEnumerable<OutboxFailure> failed, CancellationToken ct);
}
