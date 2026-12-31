using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Payments;

/// <summary>
/// Annule des commandes en attente en fermant d'abord leur session Stripe : sinon l'acheteur pourrait
/// encore payer. Une commande déjà réglée n'est jamais annulée, le webhook la passera à "Paid".
/// </summary>
public sealed class PendingOrderCanceller(CatalogDbContext db, IPaymentGateway payments, ILogger<PendingOrderCanceller> logger)
{
    /// <summary>
    /// Annule les commandes Pending d'articles qui quittent la vente (retrait admin, suspension du vendeur),
    /// même si Stripe est injoignable. N'appelle pas SaveChanges : l'appelant le fait.
    /// </summary>
    public async Task CancelForArticlesAsync(IReadOnlyCollection<Guid> articleIds, CancellationToken cancellationToken)
    {
        if (articleIds.Count == 0) return;

        List<Order> pending = await db.Orders
            .Where(o => articleIds.Contains(o.ArticleId) && o.Status == OrderStatus.Pending)
            .ToListAsync(cancellationToken);
        await CancelAllAsync(pending, cancellationToken);
    }

    /// <summary>Même règle pour les achats en attente d'un compte supprimé.</summary>
    public async Task CancelForBuyerAsync(Guid buyerId, CancellationToken cancellationToken) =>
        await CancelAllAsync(
            await db.Orders.Where(o => o.BuyerId == buyerId && o.Status == OrderStatus.Pending).ToListAsync(cancellationToken), cancellationToken);

    private async Task CancelAllAsync(List<Order> pending, CancellationToken cancellationToken)
    {
        foreach (Order order in pending)
        {
            try
            {
                await TryCancelAsync(order, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Impossible de fermer la session de paiement {SessionId} de la commande {OrderId}", order.CheckoutSessionId, order.Id);
                order.Status = OrderStatus.Cancelled;
            }
        }
    }

    /// <summary>Annule la commande, sauf si elle vient d'être réglée (renvoie alors false). N'appelle pas SaveChanges.</summary>
    public async Task<bool> TryCancelAsync(Order order, CancellationToken cancellationToken)
    {
        if (order.CheckoutSessionId is not null
            && !await payments.CloseCheckoutSessionAsync(order.CheckoutSessionId, cancellationToken))
        {
            return false;
        }

        order.Status = OrderStatus.Cancelled;
        return true;
    }
}
