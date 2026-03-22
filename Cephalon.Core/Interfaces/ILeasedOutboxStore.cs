namespace Cephalon.Core.Interfaces;

public interface ILeasedOutboxStore
{
    Task<IOutboxBatchLease> LeaseBatchAsync(int take, CancellationToken ct);
}
