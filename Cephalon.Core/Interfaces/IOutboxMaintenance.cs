namespace Cephalon.Core.Interfaces;

public interface IOutboxMaintenance
{
    Task<int> DeleteProcessedMessagesAsync(DateTimeOffset processedBeforeUtc, int maxCount, CancellationToken ct);
}
