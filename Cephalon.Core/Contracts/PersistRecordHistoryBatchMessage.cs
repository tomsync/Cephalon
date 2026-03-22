using Cephalon.Core.Interfaces;

namespace Cephalon.Core.Contracts;

public sealed record PersistRecordHistoryBatchMessage(IReadOnlyList<RecordHistoryEntry> entries) : IOutboxMessage;
