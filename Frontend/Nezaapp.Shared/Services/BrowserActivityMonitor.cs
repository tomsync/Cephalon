using Microsoft.JSInterop;

namespace Nezaapp.Shared.Services;

public sealed class BrowserActivityMonitor
{
    private readonly IJSRuntime _jsRuntime;
    private bool _initialized;

    public BrowserActivityMonitor(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
            return;

        await _jsRuntime.InvokeVoidAsync("nezaappSharedAuth.ensureActivityTracker", cancellationToken);
        _initialized = true;
    }

    public async Task<bool> HasRecentActivityAsync(TimeSpan activityWindow, CancellationToken cancellationToken = default)
    {
        var lastActivity = await GetLastActivityAsync(cancellationToken);
        if (!lastActivity.HasValue)
            return false;

        return DateTimeOffset.UtcNow - lastActivity.Value <= activityWindow;
    }

    public async Task<DateTimeOffset?> GetLastActivityAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);

        var lastActivityUnixMilliseconds = await _jsRuntime.InvokeAsync<long>(
            "nezaappSharedAuth.getLastActivityUnixMilliseconds",
            cancellationToken);

        if (lastActivityUnixMilliseconds <= 0)
            return null;

        return DateTimeOffset.FromUnixTimeMilliseconds(lastActivityUnixMilliseconds);
    }

    public async Task<bool> IsVisibleAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _jsRuntime.InvokeAsync<bool>("nezaappSharedAuth.isDocumentVisible", cancellationToken);
    }
}
