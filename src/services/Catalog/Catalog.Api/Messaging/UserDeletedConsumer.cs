using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Catalog.Api.Messaging;

/// <summary>
/// Compte supprimé (RGPD) : les articles perdent description et photos, les invendus sont retirés, le nom du vendeur disparaît et son
/// compte de paiement est fermé. Les commandes payées restent (obligation comptable), sans nom ni email.
/// Idempotent : rejouer l'évènement ne change plus rien.
/// </summary>
public sealed class UserDeletedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<UserDeletedConsumer> logger)
    : RabbitMqConsumer<UserDeletedEvent>(options, "catalog.user-deleted", scopeFactory, logger)
{
    public const string DeletedName = "Compte supprimé";

    protected override async Task HandleAsync(UserDeletedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        CatalogDbContext db = scopedServices.GetRequiredService<CatalogDbContext>();

        // En premier : le jeton encore valable de ce compte ne peut plus rien créer pendant l'effacement.
        if (!await db.DeletedUsers.AnyAsync(u => u.UserId == message.UserId, cancellationToken))
        {
            db.DeletedUsers.Add(new DeletedUser { UserId = message.UserId, DeletedAt = message.DeletedAt });
            await db.SaveChangesAsync(cancellationToken);
        }

        List<Article> articles = await db.Articles.Include(a => a.Photos)
            .Where(a => db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == message.UserId))
            .ToListAsync(cancellationToken);
        PendingOrderCanceller orders = scopedServices.GetRequiredService<PendingOrderCanceller>();
        await orders.CancelForArticlesAsync(articles.Select(a => a.Id).ToList(), cancellationToken);
        await orders.CancelForBuyerAsync(message.UserId, cancellationToken);

        List<Guid> photoIds = articles.SelectMany(a => a.Photos).Select(p => p.Id).ToList();
        foreach (Article article in articles)
        {
            // Un article vendu garde son titre, que la commande de l'acheteur porte aussi.
            if (article.Status != ArticleStatus.Sold)
            {
                article.Status = ArticleStatus.Removed;
                article.Title = "Article supprimé";
            }
            article.Description = string.Empty;
            article.Photos.Clear();
        }
        foreach (Shop shop in await db.Shops.Where(s => s.SellerId == message.UserId).ToListAsync(cancellationToken))
        {
            shop.Name = DeletedName;
            shop.Description = null;
        }
        // Les notes reçues parlent de cette personne ; celles qu'elle a données comptent dans la moyenne des autres.
        await db.Reviews.Where(r => r.SubjectId == message.UserId).ExecuteDeleteAsync(cancellationToken);
        await db.Offers.Where(o => o.BuyerId == message.UserId || o.SellerId == message.UserId).ExecuteDeleteAsync(cancellationToken);
        await db.ArticlePhotoContents.Where(c => photoIds.Contains(c.PhotoId)).ExecuteDeleteAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        SellerPayoutAccount? account = await db.SellerPayoutAccounts.FindAsync([message.UserId], cancellationToken);
        if (account is null) return;
        // Paiement arrivé pendant la suppression : fermer le compte empêcherait de verser cette vente.
        if (await db.Orders.AnyAsync(o => o.SellerId == message.UserId && o.Status != OrderStatus.Cancelled && o.TransferId == null, cancellationToken))
        {
            logger.LogWarning("Compte de paiement {StripeAccountId} gardé : une vente n'est pas terminée", account.StripeAccountId);
            return;
        }
        try
        {
            await scopedServices.GetRequiredService<IPaymentGateway>().DeleteSellerAccountAsync(account.StripeAccountId, cancellationToken);
            db.SellerPayoutAccounts.Remove(account);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is PaymentProviderException or PaymentsNotConfiguredException)
        {
            // L'identifiant est gardé : sans lui, on ne saurait plus quel compte fermer à la main.
            logger.LogWarning(ex, "Compte de paiement {StripeAccountId} à fermer à la main", account.StripeAccountId);
        }
    }
}
