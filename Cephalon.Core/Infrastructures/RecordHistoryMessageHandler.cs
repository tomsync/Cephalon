using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;

namespace Cephalon.Core.Infrastructures;

public sealed class RecordHistoryMessageHandler
{
    public Task HandleAsync(PersistRecordHistoryBatchMessage message, IRecordHistoryStore store, CancellationToken ct)
        => store.AppendAsync(message.entries, ct);
}
