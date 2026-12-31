using Catalog.Api.Domain;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Unit")]
public sealed class ParcelSizeTests
{
    [Fact]
    public void Shipping_costs_grow_with_the_parcel_size()
    {
        decimal[] costs = ParcelSize.All.Select(size => size.ShippingCost).ToArray();

        Assert.All(costs, cost => Assert.True(cost > 0));
        Assert.Equal(costs.Order(), costs);
        Assert.Equal(costs.Length, costs.Distinct().Count());
    }

    [Theory]
    [InlineData("medium", 7.90)]
    [InlineData("Medium", null)]
    [InlineData("gigantesque", null)]
    [InlineData(null, null)]
    public void Find_only_knows_the_listed_codes(string? code, double? expected) =>
        Assert.Equal((decimal?)expected, ParcelSize.Find(code)?.ShippingCost);
}
