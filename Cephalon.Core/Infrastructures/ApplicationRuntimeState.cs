using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cephalon.Core.Infrastructures;

internal sealed class ApplicationInstance : IApplicationInstance
{
    public ApplicationInstance(IHostEnvironment environment, IOptions<ServiceRuntimeSettings> runtimeOptions)
    {
        ApplicationName = ApplicationInstanceResolver.ResolveApplicationName(environment);
        InstanceId = ApplicationInstanceResolver.ResolveInstanceId(runtimeOptions.Value.InstanceId, ApplicationName);
    }

    public string ApplicationName { get; }
    public string InstanceId { get; }
}

internal sealed class ApplicationReadinessState
{
    private volatile bool _isReady;
    private string _reason = "Application is starting.";

    public bool IsReady => _isReady;
    public string Reason => _reason;

    public void MarkReady(string reason = "Application is ready.")
    {
        _reason = reason;
        _isReady = true;
    }

    public void MarkNotReady(string reason)
    {
        _reason = reason;
        _isReady = false;
    }
}

internal sealed class ApplicationLifecycleHostedService : IHostedService
{
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ApplicationReadinessState _readinessState;

    public ApplicationLifecycleHostedService(
        IHostApplicationLifetime lifetime,
        ApplicationReadinessState readinessState)
    {
        _lifetime = lifetime;
        _readinessState = readinessState;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _readinessState.MarkNotReady("Application is starting.");
        _lifetime.ApplicationStarted.Register(() => _readinessState.MarkReady());
        _lifetime.ApplicationStopping.Register(() => _readinessState.MarkNotReady("Application is stopping."));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _readinessState.MarkNotReady("Application is stopping.");
        return Task.CompletedTask;
    }
}

public sealed class OutboxPublisherState
{
    private DateTimeOffset? _lastHeartbeatUtc;
    private string? _lastError;
    private bool _hasStarted;

    public bool HasStarted => _hasStarted;
    public DateTimeOffset? LastHeartbeatUtc => _lastHeartbeatUtc;
    public string? LastError => _lastError;

    public void MarkHeartbeat()
    {
        _hasStarted = true;
        _lastHeartbeatUtc = DateTimeOffset.UtcNow;
        _lastError = null;
    }

    public void MarkFailure(Exception exception)
    {
        _hasStarted = true;
        _lastHeartbeatUtc = DateTimeOffset.UtcNow;
        _lastError = exception.Message;
    }
}
