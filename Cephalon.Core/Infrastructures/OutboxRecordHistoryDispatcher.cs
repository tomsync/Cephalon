using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;

namespace Cephalon.Core.Infrastructures;

public sealed class OutboxRecordHistoryDispatcher : IRecordHistoryDispatcher
{
    private readonly IOutboxCollector _collector;

    public OutboxRecordHistoryDispatcher(IOutboxCollector collector)
    {
        _collector = collector;
    }

    public void Enqueue(IReadOnlyList<RecordHistoryEntry> entries)
    {
        if (entries.Count == 0)
            return;

        _collector.Enqueue(new PersistRecordHistoryBatchMessage(entries));
    }
}
