using Cephalon.Core.Persistence;
using Cephalon.Core.Models.Settings;
using FluentAssertions;

namespace Cephalon.Tests.Setup;

public sealed class DatabaseMigrationExecutionPlanTests
{
    [Fact]
    public void From_ShouldReturnDisabled_WhenStartupMigrationsAreOffAndArgsDoNotRequestMigration()
    {
        var plan = DatabaseMigrationExecutionPlan.From(new DatabaseMigrationSettings(), []);

        plan.Should().Be(DatabaseMigrationExecutionPlan.Disabled);
    }

    [Fact]
    public void From_ShouldRespectExplicitTargets_WhenMigrateArgumentIsProvided()
    {
        var settings = new DatabaseMigrationSettings
        {
            ApplyOnStartup = false,
            IncludeWriteDatabase = true,
            IncludeReadDatabase = true,
            IncludeOutboxDatabase = true
        };

        var plan = DatabaseMigrationExecutionPlan.From(settings, ["--migrate=write,outbox"]);

        plan.ShouldApply.Should().BeTrue();
        plan.IncludedTargets.Should().BeEquivalentTo(["write", "outbox"]);
    }

    [Fact]
    public void From_ShouldNotExitApplication_WhenApplyingOnStartup()
    {
        var settings = new DatabaseMigrationSettings
        {
            ApplyOnStartup = true,
            ExitAfterApply = true
        };

        var plan = DatabaseMigrationExecutionPlan.From(settings, []);

        plan.ShouldApply.Should().BeTrue();
        plan.ExitAfterApply.Should().BeFalse();
    }

    [Fact]
    public void From_ShouldUseConfiguredTargets_WhenProvided()
    {
        var settings = new DatabaseMigrationSettings
        {
            ApplyOnStartup = true,
            Targets = ["identity", "analytics"]
        };

        var plan = DatabaseMigrationExecutionPlan.From(settings, []);

        plan.IncludedTargets.Should().BeEquivalentTo(["identity", "analytics"]);
    }
}
