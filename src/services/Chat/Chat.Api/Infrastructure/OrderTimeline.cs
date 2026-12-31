using System.Globalization;
using Chat.Api.Domain;
using Chat.Api.Hubs;
using Collector.Contracts.Events;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chat.Api.Infrastructure;

/// <param name="ActorId">Personne à l'origine de l'étape : seule l'autre a un message non lu.</param>
public sealed record OrderStepChange(Guid OrderId, Guid ArticleId, string ArticleTitle, Guid BuyerId, Guid SellerId, string Step, Guid ActorId, string? TrackingNumber = null);

/// <summary>Écrit les étapes de la commande (payée, envoyée, reçue) dans la conversation de l'acheteur et du vendeur.</summary>
public sealed class OrderTimeline(ChatDbContext db, ICatalogClient catalog, IHubContext<ChatHub> hub, ILogger<OrderTimeline> logger)
{
    /// <summary>Sans effet si cette étape, ou une suivante, est déjà dans le fil.</summary>
    public async Task ApplyAsync(OrderStepChange change, CancellationToken cancellationToken)
    {
        // Évènement publié par une version précédente de Catalog, sans l'article : on ne sait pas où l'écrire.
        if (change.ArticleId == Guid.Empty) return;

        Conversation conversation = await FindOrCreateAsync(change.ArticleId, change.ArticleTitle, change.BuyerId, change.SellerId, cancellationToken);
        ChatMessage message = new()
        {
            ConversationId = conversation.Id.ToString(),
            SenderId = change.ActorId,
            Content = OrderStep.Describe(change.Step) + (change.TrackingNumber is null ? "" : $" Numéro de suivi : {change.TrackingNumber}."),
            OrderStep = change.Step,
        };

        IReadOnlyList<string> before = OrderStep.Before(change.Step);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Mise à jour conditionnelle : un évènement rejoué n'écrit pas deux fois la même étape.
        int updated = await db.Conversations
            .Where(c => c.Id == conversation.Id
                && (c.OrderId != change.OrderId || c.OrderStep == null || before.Contains(c.OrderStep)))
            .ExecuteUpdateAsync(
                c => c.SetProperty(x => x.OrderId, change.OrderId)
                    .SetProperty(x => x.OrderStep, change.Step)
                    .SetProperty(x => x.LastMessageAt, message.SentAt),
                cancellationToken);
        if (updated == 0) return;

        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await ConversationEndpoints.PushAsync(
            hub, ConversationEndpoints.Participants(conversation), "MessageReceived", MessageResponse.From(message), logger);
    }

    /// <summary>Écrit une offre de prix, ou sa réponse, dans le fil. Sans effet si l'évènement est rejoué.</summary>
    public async Task ApplyOfferAsync(OfferChangedEvent offer, CancellationToken cancellationToken)
    {
        bool isAnswer = offer.Status != "Pending";
        Guid messageId = MessageIdOf(offer.OfferId, isAnswer);
        if (await db.Messages.AnyAsync(m => m.Id == messageId, cancellationToken)) return;

        Conversation conversation = await FindOrCreateAsync(offer.ArticleId, offer.ArticleTitle, offer.BuyerId, offer.SellerId, cancellationToken);
        ChatMessage message = new()
        {
            Id = messageId,
            ConversationId = conversation.Id.ToString(),
            SenderId = offer.ActorId,
            Content = DescribeOffer(offer.Amount, offer.Status),
            OrderStep = OrderStep.Offer,
        };
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        await db.Conversations.Where(c => c.Id == conversation.Id)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.LastMessageAt, message.SentAt), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await ConversationEndpoints.PushAsync(
            hub, ConversationEndpoints.Participants(conversation), "MessageReceived", MessageResponse.From(message), logger);
    }

    /// <summary>Texte neutre, lu tel quel par l'acheteur et par le vendeur.</summary>
    public static string DescribeOffer(decimal amount, string status)
    {
        string price = amount.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " €";
        return status switch
        {
            "Accepted" => $"Offre de {price} acceptée.",
            "Refused" => $"Offre de {price} refusée.",
            _ => $"Nouvelle offre : {price}.",
        };
    }

    /// <summary>Une offre donne au plus deux lignes : la proposition et la réponse. Leurs identifiants en sont déduits.</summary>
    private static Guid MessageIdOf(Guid offerId, bool isAnswer)
    {
        byte[] bytes = offerId.ToByteArray();
        if (isAnswer) bytes[0] ^= 0xFF;
        return new Guid(bytes);
    }

    /// <summary>Le site ouvre la conversation au moment de l'achat ; elle est créée ici si cet appel a échoué.</summary>
    private async Task<Conversation> FindOrCreateAsync(
        Guid articleId, string articleTitle, Guid buyerId, Guid sellerId, CancellationToken cancellationToken)
    {
        Conversation? existing = await db.Conversations.AsNoTracking()
            .SingleOrDefaultAsync(c => c.ArticleId == articleId && c.BuyerId == buyerId, cancellationToken);
        if (existing is not null) return existing;

        ArticleSeller? seller = null;
        try
        {
            seller = await catalog.GetArticleSellerAsync(articleId, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // Il ne manque que le nom du vendeur : perdre l'étape de livraison serait pire.
            logger.LogWarning(ex, "Catalog injoignable : conversation ouverte sans le nom du vendeur");
        }

        Conversation conversation = new()
        {
            ArticleId = articleId,
            BuyerId = buyerId,
            SellerId = sellerId,
            ArticleTitle = articleTitle,
            BuyerName = "Acheteur",
            ShopName = seller?.ShopName ?? "Vendeur",
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);
        return conversation;
    }
}
