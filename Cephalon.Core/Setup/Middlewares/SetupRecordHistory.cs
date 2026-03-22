using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Setup;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupRecordHistory
{
    public static void AddRecordHistory(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<RecordHistoryOptions>(builder.Configuration.GetSection(RecordHistoryOptions.SectionName));

        var options = builder.Configuration.GetSection(RecordHistoryOptions.SectionName).Get<RecordHistoryOptions>()
            ?? new RecordHistoryOptions();

        if (!options.Enabled)
        {
            builder.Services.AddScoped<IRecordHistoryDispatcher, NoOpRecordHistoryDispatcher>();
            return;
        }

        var outboxOptions = builder.Configuration.GetSection("Outbox").Get<OutboxOptions>() ?? new OutboxOptions();
        if (!outboxOptions.Enabled)
        {
            throw new InvalidOperationException(
                "RecordHistory requires the outbox to be enabled when history persistence is routed to a separate history database.");
        }

        builder.Services.AddDbContext<RecordHistoryDbContext>((serviceProvider, dbContextOptionsBuilder) =>
            dbContextOptionsBuilder.UseConfiguredDatabase(
                serviceProvider,
                builder.Configuration,
                "Databases:History",
                "HistoryDb",
                migrationsAssemblyName: null));

        builder.Services.AddScoped<IRecordHistoryStore, EfCoreRecordHistoryStore>();
        builder.Services.AddScoped<IRecordHistoryDispatcher, OutboxRecordHistoryDispatcher>();
        builder.Services.AddHostedService<RecordHistoryPartitioningHostedService>();
    }
}
