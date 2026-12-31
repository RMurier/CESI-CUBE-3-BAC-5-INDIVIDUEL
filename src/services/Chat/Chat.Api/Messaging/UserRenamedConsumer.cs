using Chat.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Chat.Api.Messaging;

/// <summary>La personne a changé de nom : ses conversations affichent le nouveau.</summary>
public sealed class UserRenamedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<UserRenamedConsumer> logger)
    : RabbitMqConsumer<UserRenamedEvent>(options, "chat.user-renamed", scopeFactory, logger)
{
    protected override async Task HandleAsync(UserRenamedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        ChatDbContext db = scopedServices.GetRequiredService<ChatDbContext>();
        await db.Conversations.Where(c => c.BuyerId == message.UserId && c.BuyerName == message.PreviousName)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.BuyerName, message.NewName), cancellationToken);
        await db.Conversations.Where(c => c.SellerId == message.UserId && c.ShopName == message.PreviousName)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.ShopName, message.NewName), cancellationToken);
    }
}
