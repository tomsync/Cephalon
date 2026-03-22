using Cephalon.Core.Extensions;
using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using FluentAssertions;

namespace Cephalon.Tests.Extensions;

public class SieveQueryableExtensionsTests
{
    [Fact]
    public void ApplySieve_ShouldFilterSortAndSearch()
    {
        var query = CreateQuery();

        var result = query.ApplySieve(new SieveModel
        {
            filters = "email@=*example.com",
            sorts = "-created_at",
            search = "bravo"
        }).ToArray();

        result.Should().ContainSingle();
        result[0].id.Should().Be(2);
    }

    [Fact]
    public void ApplySieve_ShouldFilterNestedObjectScalarCollectionAndNestedCollectionWithGroups()
    {
        var query = CreateQuery();

        var result = query.ApplySieve(new SieveModel
        {
            filters = "(profile.city==Bangkok,tags[]==vip)||orders[].items[].sku==SKU-002",
            sorts = "id"
        }).ToArray();

        result.Select(item => item.id).Should().Equal([1, 2]);
    }

    [Fact]
    public void ApplySieve_ShouldSupportNestedNumericComparisonsAndEscapedValues()
    {
        var query = CreateQuery();

        var filtered = query.ApplySieve(new SieveModel
        {
            filters = "orders[].items[].amount>=100,email!@=delta"
        }).ToArray();

        filtered.Select(item => item.id).Should().Equal([1, 3]);

        var escaped = query.ApplySieve(new SieveModel
        {
            filters = "display_name==Alice\\, Prime"
        }).ToArray();

        escaped.Should().ContainSingle();
        escaped[0].id.Should().Be(1);
    }

    [Fact]
    public void ApplySieve_ShouldSearchAcrossNestedAndCollectionProperties()
    {
        var query = CreateQuery();

        var result = query.ApplySieve(new SieveModel
        {
            search = "bangkok sku-003"
        }).ToArray();

        result.Should().ContainSingle();
        result[0].id.Should().Be(3);
    }

    [Fact]
    public void ApplySieve_ShouldSearchOnlyFieldsMarkedCanSearch()
    {
        var query = CreateQuery();

        var result = query.ApplySieve(new SieveModel
        {
            search = "staff"
        }).ToArray();

        result.Should().BeEmpty();
    }

    [Fact]
    public void ApplySieve_ShouldSearchNumericFieldsUsingContainsLike()
    {
        var query = CreateQuery();

        var result = query.ApplySieve(new SieveModel
        {
            search = "75"
        }).ToArray();

        result.Should().ContainSingle();
        result[0].id.Should().Be(2);
    }

    [Fact]
    public void ApplySieve_ShouldSortByNestedObjectProperty_WhenParentCanBeNull()
    {
        var query = CreateQuery();

        var result = query.ApplySieve(new SieveModel
        {
            sorts = "profile.rank,-created_at"
        }).ToArray();

        result.Select(item => item.id).Should().Equal([4, 2, 1, 3]);
    }

    [Fact]
    public async Task ToPagedAsync_ShouldReturnPageMetadata()
    {
        var query = CreateQuery();

        var page = await query.ToPagedAsync(new SieveModel
        {
            page = 2,
            page_size = 2,
            sorts = "id"
        });

        page.total_items.Should().Be(4);
        page.total_pages.Should().Be(2);
        page.has_previous.Should().BeTrue();
        page.has_next.Should().BeFalse();
        page.list.Select(item => item.id).Should().Equal([3, 4]);
    }

    private static IQueryable<TestGridModel> CreateQuery()
        => new[]
        {
            new TestGridModel(
                1,
                "alice@example.com",
                "Alice, Prime",
                DateTimeOffset.Parse("2026-03-01T08:00:00Z"),
                new TestProfileModel("Bangkok", 2),
                ["vip", "partner"],
                [
                    new TestOrderModel("paid", [new TestOrderItemModel("SKU-001", 150m), new TestOrderItemModel("SKU-009", 20m)]),
                    new TestOrderModel("draft", [new TestOrderItemModel("SKU-777", 5m)])
                ]),
            new TestGridModel(
                2,
                "bravo@example.com",
                "Bravo Team",
                DateTimeOffset.Parse("2026-03-02T08:00:00Z"),
                new TestProfileModel("Chiang Mai", 1),
                ["staff"],
                [
                    new TestOrderModel("draft", [new TestOrderItemModel("SKU-002", 75m)])
                ]),
            new TestGridModel(
                3,
                "charlie@example.com",
                "Charlie",
                DateTimeOffset.Parse("2026-03-03T08:00:00Z"),
                new TestProfileModel("Bangkok", 3),
                ["guest"],
                [
                    new TestOrderModel("paid", [new TestOrderItemModel("SKU-003", 200m)])
                ]),
            new TestGridModel(
                4,
                "delta@example.com",
                "Delta",
                DateTimeOffset.Parse("2026-03-04T08:00:00Z"),
                null,
                [],
                [])
        }.AsQueryable();

    private sealed record TestGridModel(
        [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] int id,
        [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] string email,
        [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] string display_name,
        [property: Sieve(CanFilter = true, CanSort = true)] DateTimeOffset created_at,
        TestProfileModel? profile,
        [property: Sieve(CanFilter = true)] string[] tags,
        TestOrderModel[] orders);

    private sealed record TestProfileModel(
        [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] string city,
        [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] int rank);

    private sealed record TestOrderModel(
        [property: Sieve(CanFilter = true)] string status,
        TestOrderItemModel[] items);

    private sealed record TestOrderItemModel(
        [property: Sieve(CanFilter = true, CanSearch = true)] string sku,
        [property: Sieve(CanFilter = true, CanSearch = true)] decimal amount);
}
