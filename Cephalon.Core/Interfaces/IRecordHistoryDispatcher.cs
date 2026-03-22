using Cephalon.Core.Contracts;

namespace Cephalon.Core.Interfaces;

public interface IRecordHistoryDispatcher
{
    void Enqueue(IReadOnlyList<RecordHistoryEntry> entries);
}
