using Microsoft.JSInterop;
using Nezaapp.Shared.Models;
using System.Text.Json;

namespace Nezaapp.Shared.Services;

public sealed class BrowserStorageService
{
    private readonly IJSRuntime _jsRuntime;
    private readonly JsonSerializerOptions _jsonSerializerOptions = new(JsonSerializerDefaults.Web);

    public BrowserStorageService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        BrowserStorageScope scope,
        CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(value, _jsonSerializerOptions);
        await _jsRuntime.InvokeVoidAsync(
            "nezaappSharedAuth.setStorageItem",
            cancellationToken,
            ResolveScope(scope),
            key,
            json);
    }

    public async Task<T?> GetAsync<T>(
        string key,
        BrowserStorageScope scope,
        CancellationToken cancellationToken = default)
    {
        var json = await _jsRuntime.InvokeAsync<string?>(
            "nezaappSharedAuth.getStorageItem",
            cancellationToken,
            ResolveScope(scope),
            key);

        return string.IsNullOrWhiteSpace(json)
            ? default
            : JsonSerializer.Deserialize<T>(json, _jsonSerializerOptions);
    }

    public async Task<T?> GetFirstAvailableAsync<T>(
        string key,
        CancellationToken cancellationToken = default)
    {
        var sessionValue = await GetAsync<T>(key, BrowserStorageScope.Session, cancellationToken);
        if (sessionValue is not null)
            return sessionValue;

        return await GetAsync<T>(key, BrowserStorageScope.Local, cancellationToken);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        await _jsRuntime.InvokeVoidAsync("nezaappSharedAuth.removeStorageItem", cancellationToken, key);
    }

    private static string ResolveScope(BrowserStorageScope scope)
        => scope == BrowserStorageScope.Session ? "session" : "local";
}
