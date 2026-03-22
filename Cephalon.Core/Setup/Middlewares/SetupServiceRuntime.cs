using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupServiceRuntime
{
    public static void AddServiceRuntime(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<ServiceRuntimeSettings>(builder.Configuration.GetSection(ServiceRuntimeSettings.SectionName));

        var runtimeSettings = builder.Configuration.GetSection(ServiceRuntimeSettings.SectionName).Get<ServiceRuntimeSettings>() ?? new();
        builder.Services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(Math.Max(5, runtimeSettings.ShutdownTimeoutSeconds));
        });

        builder.Services.AddSingleton<IApplicationInstance, ApplicationInstance>();
        builder.Services.AddSingleton<ApplicationReadinessState>();
        builder.Services.AddSingleton<OutboxPublisherState>();
        builder.Services.AddHostedService<ApplicationLifecycleHostedService>();

        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
            .AddCheck<ApplicationReadinessHealthCheck>("readiness_state", tags: ["ready"])
            .AddCheck<DbContextConnectivityHealthCheck<WriteDbContext>>("write_db", tags: ["ready"])
            .AddCheck<DbContextConnectivityHealthCheck<ReadDbContext>>("read_db", tags: ["ready"])
            .AddCheck<DbContextConnectivityHealthCheck<OutboxDbContext>>("outbox_db", tags: ["ready"])
            .AddCheck<DbContextConnectivityHealthCheck<RecordHistoryDbContext>>("history_db", tags: ["ready"])
            .AddCheck<RedisConnectivityHealthCheck>("redis", tags: ["ready"])
            .AddCheck<OutboxPublisherHealthCheck>("outbox_publisher", tags: ["ready"]);
    }

    public static void MapServiceRuntimeEndpoints(this WebApplication app)
    {
        var runtimeSettings = app.Configuration.GetSection(ServiceRuntimeSettings.SectionName).Get<ServiceRuntimeSettings>() ?? new();
        if (!runtimeSettings.EnableManagementEndpoints)
            return;

        app.MapGet(runtimeSettings.LivenessPath, (HealthCheckService healthCheckService, IApplicationInstance applicationInstance, CancellationToken ct)
                => RuntimeHealthReportWriter.WriteAsync(healthCheckService, applicationInstance, registration => registration.Tags.Contains("live"), ct))
            .AllowAnonymous();

        app.MapGet(runtimeSettings.ReadinessPath, (HealthCheckService healthCheckService, IApplicationInstance applicationInstance, CancellationToken ct)
                => RuntimeHealthReportWriter.WriteAsync(healthCheckService, applicationInstance, registration => registration.Tags.Contains("ready"), ct))
            .AllowAnonymous();
    }
}
