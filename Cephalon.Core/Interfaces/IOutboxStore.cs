using Cephalon.Core.Contracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Interfaces;

public interface IOutboxStore
{
    Task EnqueueAsync(IEnumerable<OutboxEnvelope> envelopes, CancellationToken ct);
    Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct);
    Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct);
    Task MarkFailedAsync(OutboxEnvelope failed, string error, CancellationToken ct);
}