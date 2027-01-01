using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Chat.Api.Messaging;

/// <summary>Compte supprimé (RGPD) : son nom et le texte de ses messages disparaissent, le fil de l'autre personne reste.</summary>
public sealed class UserDeletedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<UserDeletedConsumer> logger)
    : RabbitMqConsumer<UserDeletedEvent>(options, "chat.user-deleted", scopeFactory, logger)
{
    private const string DeletedName = "Compte supprimé";

    protected override async Task HandleAsync(UserDeletedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        ChatDbContext db = scopedServices.GetRequiredService<ChatDbContext>();
        await db.Messages.Where(m => m.SenderId == message.UserId && m.OrderStep == null)
            .ExecuteUpdateAsync(m => m.SetProperty(x => x.Content, ChatMessage.ErasedPlaceholder), cancellationToken);
        await db.Conversations.Where(c => c.BuyerId == message.UserId)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.BuyerName, DeletedName), cancellationToken);
        await db.Conversations.Where(c => c.SellerId == message.UserId)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.ShopName, DeletedName), cancellationToken);
    }
}
