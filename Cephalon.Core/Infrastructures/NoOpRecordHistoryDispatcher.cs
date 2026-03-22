using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;

namespace Cephalon.Core.Infrastructures;

public sealed class NoOpRecordHistoryDispatcher : IRecordHistoryDispatcher
{
    public void Enqueue(IReadOnlyList<RecordHistoryEntry> entries)
    {
    }
}
