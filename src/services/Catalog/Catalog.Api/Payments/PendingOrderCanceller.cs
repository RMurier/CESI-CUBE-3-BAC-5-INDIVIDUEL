using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Payments;

/// <summary>
/// Quand un article quitte la vente (retrait admin, suspension du vendeur), ses commandes en attente
/// sont annulées et leur session Stripe fermée : sinon l'acheteur pourrait encore payer un article
/// retiré. Best-effort côté Stripe : une session déjà payée ou expirée fait échouer l'appel, le
/// webhook garde alors l'article retiré (voir OrderEndpoints).
/// </summary>
public sealed class PendingOrderCanceller(CatalogDbContext db, IPaymentGateway payments, ILogger<PendingOrderCanceller> logger)
{
    /// <summary>Annule les commandes Pending des articles donnés. N'appelle pas SaveChanges : l'appelant le fait.</summary>
    public async Task CancelForArticlesAsync(IReadOnlyCollection<Guid> articleIds, CancellationToken cancellationToken)
    {
        if (articleIds.Count == 0) return;

        List<Order> pending = await db.Orders
            .Where(o => articleIds.Contains(o.ArticleId) && o.Status == OrderStatus.Pending)
            .ToListAsync(cancellationToken);

        foreach (Order order in pending)
        {
            if (order.CheckoutSessionId is not null)
            {
                try
                {
                    await payments.ExpireCheckoutSessionAsync(order.CheckoutSessionId, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Impossible de fermer la session de paiement {SessionId} de la commande {OrderId}", order.CheckoutSessionId, order.Id);
                }
            }
            order.Status = OrderStatus.Cancelled;
        }
    }
}
