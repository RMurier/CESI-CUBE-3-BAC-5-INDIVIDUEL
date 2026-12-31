using Catalog.Api.Domain;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Unit")]
public sealed class OrderTests
{
    [Theory]
    [InlineData(89, 4.45)]
    [InlineData(100, 5)]
    [InlineData(0.01, 0)]
    public void The_commission_is_5_percent_of_the_article_only(decimal itemPrice, decimal expected) =>
        Assert.Equal(expected, Order.ComputeCommission(itemPrice));

    [Fact]
    public void The_tracking_number_appears_with_the_shipping()
    {
        Order order = new()
        {
            ArticleId = Guid.NewGuid(), ArticleTitle = "Game Boy", BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(),
            ItemPrice = 50m, ShippingCost = 5m, CommissionAmount = 2.5m, SellerAccountId = "acct_x",
        };
        Assert.Null(order.TrackingNumber);

        order.ShippedAt = DateTimeOffset.UtcNow;

        Assert.Matches("^COL[0-9]{10}$", order.TrackingNumber);
    }
}
