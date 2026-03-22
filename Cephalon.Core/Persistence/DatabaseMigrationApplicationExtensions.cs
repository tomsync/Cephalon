using Cephalon.Core.Models.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cephalon.Core.Persistence;

public static class DatabaseMigrationApplicationExtensions
{
    public static async Task<bool> ApplyDatabaseMigrationsAsync(this WebApplication app, string[] args, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(app);

        var settings = app.Configuration.GetSection(DatabaseMigrationSettings.SectionName).Get<DatabaseMigrationSettings>()
            ?? new DatabaseMigrationSettings();
        var plan = DatabaseMigrationExecutionPlan.From(settings, args);
        if (!plan.ShouldApply)
            return false;

        await using var scope = app.Services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseMigrations");
        var migrator = scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();
        var appliedTargets = await migrator.MigrateAsync(plan, ct);

        logger.LogInformation(
            "Database migration run completed. Targets: {Targets}",
            appliedTargets.Count == 0 ? "none" : string.Join(", ", appliedTargets));

        return plan.ExitAfterApply;
    }
}
