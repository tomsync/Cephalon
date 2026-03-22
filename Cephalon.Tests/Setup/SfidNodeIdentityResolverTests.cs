using Cephalon.Core.Models.Settings;
using Cephalon.Core.Setup;
using FluentAssertions;
using Snowfake.ix;
using CephalonSnowfakeSettings = Cephalon.Core.Models.Settings.SnowfakeSettings;

namespace Cephalon.Tests.Setup;

public sealed class SfidNodeIdentityResolverTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(31, 0, 31)]
    [InlineData(32, 1, 0)]
    [InlineData(1023, 31, 31)]
    public void FromNodeSlot_ShouldMapAcrossFull1024NodeSpace(int nodeSlot, int expectedDatacenterId, int expectedWorkerId)
    {
        var identity = SfidNodeIdentityResolver.FromNodeSlot(nodeSlot);

        identity.DatacenterId.Should().Be(expectedDatacenterId);
        identity.WorkerId.Should().Be(expectedWorkerId);
        identity.WorkerCapacity.Should().Be(SfidDefaults.DefaultWorkerCapacity);
    }

    [Fact]
    public void Resolve_ShouldDistributeAutoModeAcrossDatacenterAndWorkerSpace()
    {
        var settings = new CephalonSnowfakeSettings();

        var identities = Enumerable.Range(0, 256)
            .Select(index => SfidNodeIdentityResolver.Resolve(settings, "neza-api", $"api-node-{index}"))
            .ToArray();

        identities.Select(identity => identity.DatacenterId).Distinct().Count().Should().BeGreaterThan(1);
        identities.Distinct().Count().Should().BeGreaterThan(32);
        identities.Should().OnlyContain(identity => identity.WorkerCapacity == SfidDefaults.DefaultWorkerCapacity);
    }

    [Fact]
    public void Resolve_ShouldPreserveExplicitIdentifiers()
    {
        var settings = new CephalonSnowfakeSettings
        {
            DatacenterId = 7,
            WorkerId = 29,
        };

        var identity = SfidNodeIdentityResolver.Resolve(settings, "neza-api", "api-node-1");

        identity.Should().Be(new SfidNodeIdentity(7, 29, SfidDefaults.DefaultWorkerCapacity));
    }

    [Fact]
    public void Resolve_ShouldClampExplicitIdentifiersToSupportedRanges()
    {
        var settings = new CephalonSnowfakeSettings
        {
            DatacenterId = 99,
            WorkerId = -5,
        };

        var identity = SfidNodeIdentityResolver.Resolve(settings, "neza-api", "api-node-1");

        identity.DatacenterId.Should().Be(31);
        identity.WorkerId.Should().Be(0);
        identity.WorkerCapacity.Should().Be(SfidDefaults.DefaultWorkerCapacity);
    }

    [Fact]
    public void Resolve_ShouldUseConfiguredDatacenterAndDerivedWorkerWhenOnlyDatacenterIsSpecified()
    {
        var settings = new CephalonSnowfakeSettings
        {
            DatacenterId = 3,
        };

        var identity = SfidNodeIdentityResolver.Resolve(settings, "neza-api", "api-node-42");

        identity.DatacenterId.Should().Be(3);
        identity.WorkerId.Should().BeInRange(0, SfidDefaults.DefaultFixedDatacenterAutoWorkerCapacity - 1);
        identity.WorkerCapacity.Should().Be(SfidDefaults.DefaultFixedDatacenterAutoWorkerCapacity);
    }

    [Fact]
    public void Resolve_ShouldHonorConfiguredExpandedWorkerCapacityWhenOnlyDatacenterIsSpecified()
    {
        var settings = new CephalonSnowfakeSettings
        {
            DatacenterId = 3,
            WorkerCapacity = 4096,
        };

        var identity = SfidNodeIdentityResolver.Resolve(settings, "neza-api", "api-node-42");

        identity.DatacenterId.Should().Be(3);
        identity.WorkerId.Should().BeInRange(0, 4095);
        identity.WorkerCapacity.Should().Be(4096);
    }

    [Fact]
    public void Resolve_ShouldUseDerivedDatacenterAndConfiguredWorkerWhenOnlyWorkerIsSpecified()
    {
        var settings = new CephalonSnowfakeSettings
        {
            WorkerId = 9,
        };

        var identity = SfidNodeIdentityResolver.Resolve(settings, "neza-api", "api-node-42");

        identity.DatacenterId.Should().BeInRange(0, 31);
        identity.WorkerId.Should().Be(9);
        identity.WorkerCapacity.Should().Be(SfidDefaults.DefaultWorkerCapacity);
    }

    [Fact]
    public void Resolve_ShouldClampExplicitWorkerIdentifierWhenWorkerCapacityIsNotConfigured()
    {
        var settings = new CephalonSnowfakeSettings
        {
            DatacenterId = 5,
            WorkerId = 2048,
        };

        var identity = SfidNodeIdentityResolver.Resolve(settings, "neza-api", "api-node-42");

        identity.DatacenterId.Should().Be(5);
        identity.WorkerId.Should().Be(31);
        identity.WorkerCapacity.Should().Be(SfidDefaults.DefaultWorkerCapacity);
    }

    [Fact]
    public void Resolve_ShouldPreserveExpandedExplicitWorkerIdentifierWhenWorkerCapacityIsConfigured()
    {
        var settings = new CephalonSnowfakeSettings
        {
            DatacenterId = 5,
            WorkerId = 2048,
            WorkerCapacity = 4096,
        };

        var identity = SfidNodeIdentityResolver.Resolve(settings, "neza-api", "api-node-42");

        identity.DatacenterId.Should().Be(5);
        identity.WorkerId.Should().Be(2048);
        identity.WorkerCapacity.Should().Be(4096);
    }
}
