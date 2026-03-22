using Cephalon.Core.Persistence;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cephalon.Tests.Persistence;

public class DatabaseMigratorTests
{
    [Fact]
    public async Task MigrateAsync_ShouldApplyOnlySelectedTargets()
    {
        var appliedTargets = new List<string>();
        var serviceProvider = new ServiceCollection().BuildServiceProvider();
        var migrator = new DatabaseMigrator(
            serviceProvider,
            [
                new TestMigrationTarget("write", appliedTargets),
                new TestMigrationTarget("analytics", appliedTargets)
            ],
            NullLogger<DatabaseMigrator>.Instance);

        await migrator.MigrateAsync(new DatabaseMigrationExecutionPlan(true, false, ["analytics"]));

        appliedTargets.Should().Equal("analytics");
    }

    [Fact]
    public async Task MigrateAsync_ShouldSkipTargets_WhenPredicateReturnsFalse()
    {
        var appliedTargets = new List<string>();
        var serviceProvider = new ServiceCollection().BuildServiceProvider();
        var migrator = new DatabaseMigrator(
            serviceProvider,
            [new TestMigrationTarget("outbox", appliedTargets, canApply: false)],
            NullLogger<DatabaseMigrator>.Instance);

        await migrator.MigrateAsync(new DatabaseMigrationExecutionPlan(true, false, ["outbox"]));

        appliedTargets.Should().BeEmpty();
    }

    private sealed class TestMigrationTarget : IDatabaseMigrationTarget
    {
        private readonly List<string> _appliedTargets;
        private readonly bool _canApply;

        public TestMigrationTarget(string name, List<string> appliedTargets, bool canApply = true)
        {
            Name = name;
            _appliedTargets = appliedTargets;
            _canApply = canApply;
        }

        public string Name { get; }

        public Type DbContextType => typeof(object);

        public ValueTask<bool> CanApplyAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
            => ValueTask.FromResult(_canApply);

        public Task ApplyAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
        {
            _appliedTargets.Add(Name);
            return Task.CompletedTask;
        }
    }
}
