using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Snowfake.ef;
using Snowfake.ix;
using Snowfake.ix.Abstractions;
using System.Collections.Concurrent;

namespace Snowfake.Test;

public class SnowfakeGeneratorTests
{
    [Fact]
    public void NextId_ShouldProduceAscendingValues()
    {
        var generator = CreateGenerator(datacenterId: 1, workerId: 3);

        var values = Enumerable.Range(0, 512)
            .Select(_ => generator.NextId())
            .ToArray();

        values.Should().OnlyHaveUniqueItems();
        values.Should().BeInAscendingOrder();
    }

    [Fact]
    public void Next_ShouldProduceTypedIdentifier()
    {
        var generator = CreateGenerator(datacenterId: 1, workerId: 7);

        var identifier = generator.Next<OrderId>();

        identifier.Value.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AddSnowfake_ShouldBootstrapRuntimeFromConfigurationAndEnvironment()
    {
        var previousGenerator = SfidRuntime.Current;

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(
                [
                    new KeyValuePair<string, string?>("Snowfake:DatacenterId", "4"),
                    new KeyValuePair<string, string?>("Snowfake:WorkerCapacity", "1024"),
                    new KeyValuePair<string, string?>("ServiceRuntime:InstanceId", "api-42"),
                ])
                .Build();

            var services = new ServiceCollection();
            services.AddSnowfake(
                configuration,
                new TestHostEnvironment
                {
                    ApplicationName = "Neza.Api",
                });

            using var provider = services.BuildServiceProvider();
            var generator = provider.GetRequiredService<ISfidGenerator>();

            generator.Should().BeSameAs(SfidRuntime.Current);

            var parts = generator.Decompose(generator.NextId());
            parts.DatacenterId.Should().Be(4);
            parts.WorkerId.Should().BeInRange(0, 1023);
        }
        finally
        {
            SfidRuntime.UseGenerator(previousGenerator);
        }
    }

    [Fact]
    public void AddSnowfake_ShouldSupportManualApplicationMetadata()
    {
        var previousGenerator = SfidRuntime.Current;

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(
                [
                    new KeyValuePair<string, string?>("Snowfake:DatacenterId", "9"),
                    new KeyValuePair<string, string?>("Snowfake:WorkerId", "2048"),
                    new KeyValuePair<string, string?>("Snowfake:WorkerCapacity", "4096"),
                ])
                .Build();

            var services = new ServiceCollection();
            services.AddSnowfake(configuration, "orders-api", "orders-api-7");

            using var provider = services.BuildServiceProvider();
            var generator = provider.GetRequiredService<ISfidGenerator>();
            var parts = generator.Decompose(generator.NextId());

            parts.DatacenterId.Should().Be(9);
            parts.WorkerId.Should().Be(2048);
        }
        finally
        {
            SfidRuntime.UseGenerator(previousGenerator);
        }
    }

    [Fact]
    public void AddSnowfake_ShouldSupportCodeBasedConfiguration()
    {
        var previousGenerator = SfidRuntime.Current;

        try
        {
            var services = new ServiceCollection();
            services.AddSnowfake(options =>
            {
                options.DatacenterId = 2;
                options.WorkerId = 55;
                options.WorkerCapacity = 64;
            });

            using var provider = services.BuildServiceProvider();
            var generator = provider.GetRequiredService<ISfidGenerator>();
            var parts = generator.Decompose(generator.NextId());

            parts.DatacenterId.Should().Be(2);
            parts.WorkerId.Should().Be(55);
        }
        finally
        {
            SfidRuntime.UseGenerator(previousGenerator);
        }
    }

    [Fact]
    public void Generate_ShouldUseBootstrappedRuntimeGenerator()
    {
        var previousGenerator = SfidRuntime.Current;
        var fixedTime = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-03-18T01:02:03Z"));

        try
        {
            var runtimeGenerator = (SfidGenerator)SfidRuntime.Bootstrap(
                new SfidOptions
                {
                    DatacenterId = 6,
                    WorkerId = 11,
                },
                fixedTime);

            var identifier = Sfid.Generate();
            var parts = runtimeGenerator.Decompose(identifier.Value);

            parts.Timestamp.Should().Be(fixedTime.GetUtcNow());
            parts.DatacenterId.Should().Be(6);
            parts.WorkerId.Should().Be(11);
            parts.Sequence.Should().Be(0);
        }
        finally
        {
            SfidRuntime.UseGenerator(previousGenerator);
        }
    }

    [Fact]
    public async Task NextId_ShouldRemainUniqueAcrossConcurrentCalls()
    {
        var generator = CreateGenerator(datacenterId: 2, workerId: 9);
        var values = new ConcurrentBag<long>();

        await Parallel.ForEachAsync(
            Enumerable.Range(0, 10_000),
            async (_, _) =>
            {
                values.Add(generator.NextId());
                await Task.CompletedTask;
            });

        values.Should().HaveCount(10_000);
        values.Distinct().Should().HaveCount(10_000);
    }

    [Fact]
    public void NextId_ShouldRemainUniqueAcrossClusterNodes()
    {
        var leftGenerator = CreateGenerator(datacenterId: 3, workerId: 1);
        var rightGenerator = CreateGenerator(datacenterId: 3, workerId: 2);

        var leftValue = leftGenerator.NextId();
        var rightValue = rightGenerator.NextId();

        leftValue.Should().NotBe(rightValue);

        var leftParts = leftGenerator.Decompose(leftValue);
        var rightParts = rightGenerator.Decompose(rightValue);

        leftParts.DatacenterId.Should().Be(3);
        leftParts.WorkerId.Should().Be(1);
        rightParts.DatacenterId.Should().Be(3);
        rightParts.WorkerId.Should().Be(2);
    }

    [Fact]
    public void Decompose_ShouldReturnTimestampNodeAndSequence()
    {
        var fixedTime = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-03-18T00:00:00Z"));
        var generator = CreateGenerator(datacenterId: 4, workerId: 5, timeProvider: fixedTime);

        var firstValue = generator.NextId();
        var secondValue = generator.NextId();

        var firstParts = generator.Decompose(firstValue);
        var secondParts = generator.Decompose(secondValue);

        firstParts.Timestamp.Should().Be(fixedTime.GetUtcNow());
        firstParts.DatacenterId.Should().Be(4);
        firstParts.WorkerId.Should().Be(5);
        firstParts.Sequence.Should().Be(0);
        secondParts.Sequence.Should().Be(1);
    }

    [Fact]
    public void Decompose_ShouldSupportExpandedWorkerCapacity()
    {
        var fixedTime = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-03-18T05:00:00Z"));
        var generator = CreateGenerator(datacenterId: 4, workerId: 777, workerCapacity: 1024, timeProvider: fixedTime);

        var firstValue = generator.NextId();
        var secondValue = generator.NextId();

        var firstParts = generator.Decompose(firstValue);
        var secondParts = generator.Decompose(secondValue);

        firstParts.Timestamp.Should().Be(fixedTime.GetUtcNow());
        firstParts.DatacenterId.Should().Be(4);
        firstParts.WorkerId.Should().Be(777);
        firstParts.Sequence.Should().Be(0);
        secondParts.WorkerId.Should().Be(777);
        secondParts.Sequence.Should().Be(1);
    }

    [Fact]
    public void NextId_ShouldRemainUniqueAcrossExpandedWorkerSlots()
    {
        var leftGenerator = CreateGenerator(datacenterId: 3, workerId: 511, workerCapacity: 1024);
        var rightGenerator = CreateGenerator(datacenterId: 3, workerId: 512, workerCapacity: 1024);

        var leftValue = leftGenerator.NextId();
        var rightValue = rightGenerator.NextId();

        leftValue.Should().NotBe(rightValue);

        var leftParts = leftGenerator.Decompose(leftValue);
        var rightParts = rightGenerator.Decompose(rightValue);

        leftParts.DatacenterId.Should().Be(3);
        leftParts.WorkerId.Should().Be(511);
        rightParts.DatacenterId.Should().Be(3);
        rightParts.WorkerId.Should().Be(512);
    }

    [Fact]
    public void Int64Converter_ShouldRoundTripTypedIdentifier()
    {
        var converter = new SfidToInt64Converter<OrderId>();
        var identifier = new OrderId(123456789012345678);

        var converted = converter.ConvertToProviderExpression.Compile()(identifier);
        var restored = converter.ConvertFromProviderExpression.Compile()(converted);

        converted.Should().Be(identifier.Value);
        restored.Should().Be(identifier);
    }

    [Fact]
    public void StringConverter_ShouldRoundTripTypedIdentifier()
    {
        var converter = new SfidToStringConverter<OrderId>();
        var identifier = new OrderId(123456789012345678);

        var converted = converter.ConvertToProviderExpression.Compile()(identifier);
        var restored = converter.ConvertFromProviderExpression.Compile()(converted);

        converted.Should().Be("123456789012345678");
        restored.Should().Be(identifier);
    }

    [Fact]
    public void HasSnowfakeKey_ShouldConfigureStringStorageForUnsupportedProviders()
    {
        var options = new DbContextOptionsBuilder<StringStorageDbContext>()
            .UseInMemoryDatabase(Guid.CreateVersion7().ToString("N"))
            .Options;

        using var context = new StringStorageDbContext(options);
        var entityType = context.Model.FindEntityType(typeof(OrderEntity));
        var property = entityType?.FindProperty(nameof(OrderEntity.Id));

        property.Should().NotBeNull();
        property!.ValueGenerated.Should().Be(ValueGenerated.Never);
        property.GetMaxLength().Should().Be(32);
        property.GetValueConverter().Should().BeOfType<SfidToStringConverter<OrderId>>();
        property.GetValueComparer().Should().BeOfType<SfidValueComparer<OrderId>>();
    }

    [Fact]
    public void AssignSnowfakeKeys_ShouldGenerateIdentifiersDuringSaveChangesOnly()
    {
        var previousGenerator = SfidRuntime.Current;
        var fixedTime = new AdjustableTimeProvider(DateTimeOffset.Parse("2026-03-18T02:03:04Z"));

        try
        {
            var runtimeGenerator = (SfidGenerator)SfidRuntime.Bootstrap(
                new SfidOptions
                {
                    DatacenterId = 8,
                    WorkerId = 12,
                },
                fixedTime);

            var options = new DbContextOptionsBuilder<AutoGeneratedKeyDbContext>()
                .UseInMemoryDatabase(Guid.CreateVersion7().ToString("N"))
                .Options;

            using var context = new AutoGeneratedKeyDbContext(options);
            var entity = new AutoGeneratedOrderEntity();

            context.Orders.Add(entity);
            entity.id.Should().Be(default(OrderId));

            context.SaveChanges();

            entity.id.Should().NotBe(default(OrderId));

            var parts = runtimeGenerator.Decompose(entity.id.Value);
            parts.Timestamp.Should().Be(fixedTime.GetUtcNow());
            parts.DatacenterId.Should().Be(8);
            parts.WorkerId.Should().Be(12);
            parts.Sequence.Should().Be(0);
        }
        finally
        {
            SfidRuntime.UseGenerator(previousGenerator);
        }
    }

    [Fact]
    public void AssignSnowfakeKeys_ShouldPreserveExplicitIdentifiers()
    {
        var previousGenerator = SfidRuntime.Current;

        try
        {
            SfidRuntime.Bootstrap(
                new SfidOptions
                {
                    DatacenterId = 9,
                    WorkerId = 3,
                });

            var options = new DbContextOptionsBuilder<AutoGeneratedKeyDbContext>()
                .UseInMemoryDatabase(Guid.CreateVersion7().ToString("N"))
                .Options;

            using var context = new AutoGeneratedKeyDbContext(options);
            var entity = new AutoGeneratedOrderEntity
            {
                id = new OrderId(9876543210)
            };

            context.Orders.Add(entity);
            context.SaveChanges();

            entity.id.Should().Be(new OrderId(9876543210));
        }
        finally
        {
            SfidRuntime.UseGenerator(previousGenerator);
        }
    }

    [Fact]
    public void AssignSnowfakeKeys_ShouldPropagateGeneratedKeysToTrackedForeignKeys()
    {
        var previousGenerator = SfidRuntime.Current;

        try
        {
            SfidRuntime.Bootstrap(
                new SfidOptions
                {
                    DatacenterId = 10,
                    WorkerId = 14,
                });

            var options = new DbContextOptionsBuilder<AutoGeneratedRelationshipDbContext>()
                .UseInMemoryDatabase(Guid.CreateVersion7().ToString("N"))
                .Options;

            using var context = new AutoGeneratedRelationshipDbContext(options);
            var order = new AutoGeneratedParentEntity();
            var line = new AutoGeneratedChildEntity
            {
                order = order
            };

            context.Add(line);
            context.SaveChanges();

            order.id.Should().NotBe(default(OrderId));
            line.order_id.Should().Be(order.id);
        }
        finally
        {
            SfidRuntime.UseGenerator(previousGenerator);
        }
    }

    private static SfidGenerator CreateGenerator(int datacenterId, int workerId, int workerCapacity = SfidDefaults.DefaultWorkerCapacity, TimeProvider? timeProvider = null)
    {
        return new SfidGenerator(
            new SfidOptions
            {
                DatacenterId = datacenterId,
                WorkerId = workerId,
                WorkerCapacity = workerCapacity,
            },
            timeProvider);
    }

    private readonly record struct OrderId(long Value) : ISfid<OrderId>
    {
        public static OrderId FromInt64(long value)
            => new(value);
    }

    private sealed class OrderEntity
    {
        public OrderId Id { get; set; }
    }

    private sealed class AutoGeneratedOrderEntity
    {
        public OrderId id { get; set; }
    }

    private sealed class AutoGeneratedParentEntity
    {
        public OrderId id { get; set; }
        public List<AutoGeneratedChildEntity> lines { get; set; } = [];
    }

    private sealed class AutoGeneratedChildEntity
    {
        public int id { get; set; }
        public OrderId order_id { get; set; }
        public AutoGeneratedParentEntity? order { get; set; }
    }

    private sealed class StringStorageDbContext(DbContextOptions<StringStorageDbContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OrderEntity>(entity =>
            {
                entity.HasKey(order => order.Id);
                entity.Property(order => order.Id).HasSnowfakeKey(SfidStorageKind.String);
            });
        }
    }

    private sealed class AutoGeneratedKeyDbContext(DbContextOptions<AutoGeneratedKeyDbContext> options) : DbContext(options)
    {
        public DbSet<AutoGeneratedOrderEntity> Orders => Set<AutoGeneratedOrderEntity>();

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            this.AssignSnowfakeKeys();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            this.AssignSnowfakeKeys();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AutoGeneratedOrderEntity>(entity =>
            {
                entity.HasKey(order => order.id);
                entity.Property(order => order.id).HasSnowfakeKey();
            });
        }
    }

    private sealed class AutoGeneratedRelationshipDbContext(DbContextOptions<AutoGeneratedRelationshipDbContext> options) : DbContext(options)
    {
        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            this.AssignSnowfakeKeys();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AutoGeneratedParentEntity>(entity =>
            {
                entity.HasKey(order => order.id);
                entity.Property(order => order.id).HasSnowfakeKey();
                entity.HasMany(order => order.lines)
                    .WithOne(line => line.order)
                    .HasForeignKey(line => line.order_id);
            });

            modelBuilder.Entity<AutoGeneratedChildEntity>(entity =>
            {
                entity.HasKey(line => line.id);
            });
        }
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset initialValue) : TimeProvider
    {
        private long _currentUnixTimeMilliseconds = initialValue.ToUnixTimeMilliseconds();

        public override DateTimeOffset GetUtcNow()
            => DateTimeOffset.FromUnixTimeMilliseconds(Interlocked.Read(ref _currentUnixTimeMilliseconds));

        public void Advance(TimeSpan duration)
            => Interlocked.Add(ref _currentUnixTimeMilliseconds, (long)duration.TotalMilliseconds);
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "app";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = default!;
    }
}
