namespace Chat.Api.Domain;

/// <summary>
/// Échange entre un acheteur et le vendeur d'un article : une seule conversation par acheteur et par article.
/// Titre et noms sont recopiés à la création, pour ne pas rappeler Catalog ou Identity à chaque affichage.
/// </summary>
public sealed class Conversation
{
    public Guid Id { get; init; } = Guid.NewGuid();

    // Ids des autres services (Catalog, Identity) : pas de clé étrangère cross-service.
    public required Guid ArticleId { get; init; }
    public required Guid BuyerId { get; init; }
    public required Guid SellerId { get; init; }

    public required string ArticleTitle { get; init; }
    public required string BuyerName { get; init; }
    public required string ShopName { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    // Commande de l'acheteur sur cet article, recopiée des évènements de Catalog.
    public Guid? OrderId { get; set; }

    /// <summary>Dernière étape connue (<see cref="Domain.OrderStep"/>), null tant que rien n'est payé.</summary>
    public string? OrderStep { get; set; }

    /// <summary>Null tant que rien n'a été écrit : la conversation n'apparaît alors dans aucune liste.</summary>
    public DateTimeOffset? LastMessageAt { get; set; }

    // Messages lus jusqu'à cette date, pour compter les non lus de chacun.
    public DateTimeOffset BuyerReadAt { get; set; }
    public DateTimeOffset SellerReadAt { get; set; }

    public bool IsParticipant(Guid userId) => userId == BuyerId || userId == SellerId;

    /// <summary>Renvoie false si ces messages étaient déjà lus.</summary>
    public bool MarkRead(Guid userId, DateTimeOffset upTo)
    {
        if (userId == BuyerId && upTo > BuyerReadAt)
        {
            BuyerReadAt = upTo;
            return true;
        }

        if (userId == SellerId && upTo > SellerReadAt)
        {
            SellerReadAt = upTo;
            return true;
        }

        return false;
    }
}
