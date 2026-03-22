using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Setup;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupOutbox
{
    public static void AddOutbox(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<OutboxOptions>(builder.Configuration.GetSection("Outbox"));
        builder.Services.AddScoped<IOutboxCollector, OutboxCollector>();
        builder.Services.AddScoped<IMessageTransactionSettingsResolver, MessageTransactionSettingsResolver>();
        builder.Services.AddScoped<IMessageExecutor, WolverineMessageExecutor>();

        var outboxOptions = builder.Configuration.GetSection("Outbox").Get<OutboxOptions>() ?? new OutboxOptions();
        if (!outboxOptions.Enabled)
            return;

        builder.Services.AddSingleton<IOutboxTypeMap>(_ =>
        {
            var map = new OutboxTypeMap();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                map.RegisterAssembly(assembly, type => typeof(IOutboxMessage).IsAssignableFrom(type));
            }

            return map;
        });

        switch (outboxOptions.Provider)
        {
            case OutboxProvider.EfCoreSameDb:
                builder.Services.AddScoped<IOutboxStore, EfCoreOutboxStore>();
                break;

            case OutboxProvider.EfCoreSeparateDb:
                var defaultConnectionStringName = string.IsNullOrWhiteSpace(outboxOptions.ConnectionStringName)
                    ? "OutboxDb"
                    : outboxOptions.ConnectionStringName;

                builder.Services.AddDbContext<OutboxDbContext>((serviceProvider, options) =>
                    options.UseConfiguredDatabase(
                        serviceProvider,
                        builder.Configuration,
                        "Databases:Outbox",
                        defaultConnectionStringName,
                        migrationsAssemblyName: null));
                builder.Services.AddScoped<IOutboxStore, EfCoreSeparateOutboxStore>();
                break;

            case OutboxProvider.RedisStreams:
                builder.Services.AddConfiguredRedis(builder.Configuration);
                builder.Services.Configure<RedisOutboxOptions>(builder.Configuration.GetSection("Outbox:Redis"));
                builder.Services.AddScoped<IOutboxStore, RedisStreamOutboxStore>();
                break;
        }

        builder.Services.AddHostedService<OutboxPublisherService>();
        builder.Services.AddHostedService<OutboxRetentionService>();
    }
}
