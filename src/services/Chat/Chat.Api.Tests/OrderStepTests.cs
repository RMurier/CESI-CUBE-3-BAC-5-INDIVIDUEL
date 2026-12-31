using Chat.Api.Domain;
using Xunit;

namespace Chat.Api.Tests;

[Trait("Category", "Unit")]
public sealed class OrderStepTests
{
    [Fact]
    public void Steps_only_move_forward()
    {
        Assert.Empty(OrderStep.Before(OrderStep.Paid));
        Assert.Equal([OrderStep.Paid, OrderStep.Shipped], OrderStep.Before(OrderStep.Received));
    }
}
