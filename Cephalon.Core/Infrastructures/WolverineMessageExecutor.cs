using Cephalon.Core.Interfaces;
using Wolverine;

namespace Cephalon.Core.Infrastructures;

public sealed class WolverineMessageExecutor : IMessageExecutor
{
    private readonly IMessageBus _messageBus;
    private readonly IOutboxCollector _collector;

    public WolverineMessageExecutor(
        IMessageBus messageBus,
        IOutboxCollector collector)
    {
        _messageBus = messageBus;
        _collector = collector;
    }

    public Task InvokeAsync(object message, CancellationToken ct = default)
        => ExecuteAsync(
            async cancellationToken =>
            {
                await _messageBus.InvokeAsync(message, cancellationToken);
                return true;
            },
            ct);

    public Task<TResult> InvokeAsync<TResult>(object message, CancellationToken ct = default)
        => ExecuteAsync(cancellationToken => _messageBus.InvokeAsync<TResult>(message, cancellationToken), ct);

    private async Task<TResult> ExecuteAsync<TResult>(
        Func<CancellationToken, Task<TResult>> execute,
        CancellationToken ct)
    {
        try
        {
            return await execute(ct);
        }
        finally
        {
            _collector.DequeueAll();
        }
    }
}
