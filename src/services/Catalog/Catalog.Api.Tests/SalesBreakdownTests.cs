using Catalog.Api.Infrastructure;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Unit")]
public sealed class SalesBreakdownTests
{
    [Fact]
    public void Every_euro_paid_by_buyers_has_exactly_one_destination()
    {
        SalesBreakdown sales = SalesBreakdown.From(
        [
            new SalesGroup(AtPayment: true, Released: true, NothingForSeller: false, 1, 0, 99m, 4.90m, 5.20m, 3.52m),
            new SalesGroup(AtPayment: false, Released: true, NothingForSeller: false, 1, 0, 100m, 10m, 5.50m, 1.80m),
            new SalesGroup(AtPayment: false, Released: false, NothingForSeller: false, 2, 1, 40m, 9.80m, 2.49m, 1m),
            new SalesGroup(AtPayment: false, Released: true, NothingForSeller: true, 1, 0, 0.01m, 24.90m, 1.25m, 0.60m),
        ]);

        Assert.Equal(new SalesBreakdown(5, 1, 288.61m, 98.70m + 94.50m, 37.51m, 44.70m, 6.92m, 6.28m), sales);
        Assert.Equal(sales.Total, sales.PaidToSellers + sales.HeldForSellers + sales.Shipping + sales.PaymentFees + sales.Kept);
    }

    [Fact]
    public void No_sale_gives_zero_everywhere() =>
        Assert.Equal(new SalesBreakdown(0, 0, 0m, 0m, 0m, 0m, 0m, 0m), SalesBreakdown.From([]));
}
