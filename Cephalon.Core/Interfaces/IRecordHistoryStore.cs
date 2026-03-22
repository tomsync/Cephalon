using Cephalon.Core.Contracts;

namespace Cephalon.Core.Interfaces;

public interface IRecordHistoryStore
{
    Task AppendAsync(IEnumerable<RecordHistoryEntry> entries, CancellationToken ct);
}
