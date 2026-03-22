using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Cephalon.Core.Infrastructures;

internal sealed class ApplicationReadinessHealthCheck : IHealthCheck
{
    private readonly ApplicationReadinessState _readinessState;

    public ApplicationReadinessHealthCheck(ApplicationReadinessState readinessState)
    {
        _readinessState = readinessState;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var result = _readinessState.IsReady
            ? HealthCheckResult.Healthy(_readinessState.Reason)
            : HealthCheckResult.Unhealthy(_readinessState.Reason);

        return Task.FromResult(result);
    }
}

internal sealed class DbContextConnectivityHealthCheck<TContext> : IHealthCheck
    where TContext : DbContext
{
    private readonly IServiceScopeFactory _scopeFactory;

    public DbContextConnectivityHealthCheck(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetService<TContext>();
        if (dbContext is null)
            return HealthCheckResult.Healthy($"{typeof(TContext).Name} is not registered.");

        try
        {
            return await dbContext.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy($"{typeof(TContext).Name} is reachable.")
                : HealthCheckResult.Unhealthy($"{typeof(TContext).Name} is unreachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"{typeof(TContext).Name} health probe failed.", ex);
        }
    }
}

internal sealed class RedisConnectivityHealthCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopeFactory;

    public RedisConnectivityHealthCheck(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var multiplexer = scope.ServiceProvider.GetService<IConnectionMultiplexer>();
        if (multiplexer is null)
            return HealthCheckResult.Healthy("Redis is not configured.");

        try
        {
            var latency = await multiplexer.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy($"Redis reachable in {latency.TotalMilliseconds:F0} ms.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis health probe failed.", ex);
        }
    }
}

internal sealed class OutboxPublisherHealthCheck : IHealthCheck
{
    private readonly OutboxPublisherState _publisherState;
    private readonly OutboxOptions _outboxOptions;
    private readonly ServiceRuntimeSettings _runtimeSettings;

    public OutboxPublisherHealthCheck(
        OutboxPublisherState publisherState,
        IOptions<OutboxOptions> outboxOptions,
        IOptions<ServiceRuntimeSettings> runtimeSettings)
    {
        _publisherState = publisherState;
        _outboxOptions = outboxOptions.Value;
        _runtimeSettings = runtimeSettings.Value;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!_outboxOptions.Enabled)
            return Task.FromResult(HealthCheckResult.Healthy("Outbox is disabled."));

        if (!_publisherState.HasStarted)
            return Task.FromResult(HealthCheckResult.Degraded("Outbox publisher is starting."));

        var lastHeartbeatUtc = _publisherState.LastHeartbeatUtc;
        if (lastHeartbeatUtc is null)
            return Task.FromResult(HealthCheckResult.Unhealthy("Outbox publisher heartbeat is unavailable."));

        var timeoutSeconds = Math.Max(5, _runtimeSettings.OutboxHeartbeatTimeoutSeconds);
        if (DateTimeOffset.UtcNow - lastHeartbeatUtc > TimeSpan.FromSeconds(timeoutSeconds))
            return Task.FromResult(HealthCheckResult.Unhealthy("Outbox publisher heartbeat is stale."));

        if (!string.IsNullOrWhiteSpace(_publisherState.LastError))
            return Task.FromResult(HealthCheckResult.Degraded(_publisherState.LastError));

        return Task.FromResult(HealthCheckResult.Healthy("Outbox publisher heartbeat is healthy."));
    }
}

internal static class RuntimeHealthReportWriter
{
    public static async Task<IResult> WriteAsync(
        HealthCheckService healthCheckService,
        IApplicationInstance applicationInstance,
        Func<HealthCheckRegistration, bool> predicate,
        CancellationToken ct)
    {
        var report = await healthCheckService.CheckHealthAsync(predicate, ct);

        var body = new
        {
            status = report.Status.ToString(),
            app_name = applicationInstance.ApplicationName,
            instance_id = applicationInstance.InstanceId,
            duration_ms = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.ToDictionary(
                entry => entry.Key,
                entry => new
                {
                    status = entry.Value.Status.ToString(),
                    description = entry.Value.Description
                })
        };

        var statusCode = report.Status switch
        {
            HealthStatus.Healthy => StatusCodes.Status200OK,
            HealthStatus.Degraded => StatusCodes.Status200OK,
            _ => StatusCodes.Status503ServiceUnavailable
        };

        return Results.Json(body, statusCode: statusCode);
    }
}
