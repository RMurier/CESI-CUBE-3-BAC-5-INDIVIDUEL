using Catalog.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Prometheus;

namespace Catalog.Api.Infrastructure;

/// <summary>Sommes d'un groupe de commandes payées.</summary>
/// <param name="AtPayment">Anciennes commandes : le vendeur a reçu sa part dès le paiement, port compris.</param>
/// <param name="Released">Le vendeur a été payé.</param>
/// <param name="NothingForSeller">La commission dépasse le prix de l'article.</param>
/// <param name="UnknownFees">Commandes dont les frais de paiement ne sont pas encore connus.</param>
public sealed record SalesGroup(bool AtPayment, bool Released, bool NothingForSeller, int Count, int UnknownFees, decimal ItemPrice, decimal ShippingCost, decimal Commission, decimal PaymentFee);

/// <summary>Où est passé l'argent des ventes. La somme des parts est toujours égale à <paramref name="Total"/>.</summary>
/// <param name="Kept">Ce qui reste à Collector : la commission moins les frais du prestataire de paiement.</param>
public sealed record SalesBreakdown(int Count, int UnknownFees, decimal Total, decimal PaidToSellers, decimal HeldForSellers, decimal Shipping, decimal PaymentFees, decimal Kept)
{
    public static SalesBreakdown From(IReadOnlyCollection<SalesGroup> groups)
    {
        static decimal SellerPart(SalesGroup g) =>
            g.NothingForSeller ? 0m : (g.AtPayment ? g.ItemPrice + g.ShippingCost : g.ItemPrice) - g.Commission;

        decimal total = groups.Sum(g => g.ItemPrice + g.ShippingCost);
        decimal paidToSellers = groups.Where(g => g.AtPayment || g.Released).Sum(SellerPart);
        decimal heldForSellers = groups.Where(g => !g.AtPayment && !g.Released).Sum(SellerPart);
        decimal shipping = groups.Where(g => !g.AtPayment).Sum(g => g.ShippingCost);
        decimal fees = groups.Sum(g => g.PaymentFee);
        return new SalesBreakdown(
            groups.Sum(g => g.Count), groups.Sum(g => g.UnknownFees), total, paidToSellers, heldForSellers, shipping, fees,
            Kept: total - paidToSellers - heldForSellers - shipping - fees);
    }
}

/// <summary>
/// Répartition de l'argent des ventes, pour Grafana. Relue en base à chaque passage de Prometheus : les totaux
/// restent justes après un redémarrage, et chaque réplica annonce les mêmes (le tableau de bord prend le maximum).
/// </summary>
public static class SalesMetrics
{
    private static readonly Gauge Money = Metrics.CreateGauge(
        "collector_sales_euros", "Argent des ventes payées depuis le début, par destination, en euros.", "part");

    private static readonly Gauge Count = Metrics.CreateGauge("collector_sales_count", "Nombre de ventes payées depuis le début.");

    private static readonly Gauge UnknownFees = Metrics.CreateGauge(
        "collector_sales_unknown_fees", "Ventes dont les frais de paiement ne sont pas encore connus.");

    /// <summary>Plus court que le délai de Prometheus : une base lente ne doit pas faire perdre les autres métriques.</summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(3);

    public static void CollectSalesMetrics(this IServiceProvider services, ILogger logger) =>
        Metrics.DefaultRegistry.AddBeforeCollectCallback(async cancellationToken =>
        {
            try
            {
                using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(ReadTimeout);
                using IServiceScope scope = services.CreateScope();
                Publish(await ReadAsync(scope.ServiceProvider.GetRequiredService<CatalogDbContext>(), timeout.Token));
            }
            catch (Exception ex)
            {
                // Base lente ou injoignable : garder les dernières valeurs et laisser passer les autres métriques.
                logger.LogWarning(ex, "Répartition des ventes non mise à jour");
            }
        });

    public static async Task<SalesBreakdown> ReadAsync(CatalogDbContext db, CancellationToken cancellationToken)
    {
        List<SalesGroup> groups = await db.Orders
            .Where(o => o.Status == OrderStatus.Paid)
            .GroupBy(o => new { AtPayment = o.TransferId == Order.TransferredAtPayment, Released = o.TransferId != null, NothingForSeller = o.TransferId != Order.TransferredAtPayment && o.ItemPrice <= o.CommissionAmount })
            .Select(g => new SalesGroup(
                g.Key.AtPayment, g.Key.Released, g.Key.NothingForSeller, g.Count(), g.Count(o => o.PaymentFee == null), g.Sum(o => o.ItemPrice), g.Sum(o => o.ShippingCost),
                g.Sum(o => o.CommissionAmount), g.Sum(o => o.PaymentFee ?? 0m)))
            .ToListAsync(cancellationToken);
        return SalesBreakdown.From(groups);
    }

    private static void Publish(SalesBreakdown sales)
    {
        Count.Set(sales.Count);
        UnknownFees.Set(sales.UnknownFees);
        Money.WithLabels("total").Set((double)sales.Total);
        Money.WithLabels("vendeurs").Set((double)sales.PaidToSellers);
        Money.WithLabels("vendeurs_en_attente").Set((double)sales.HeldForSellers);
        Money.WithLabels("frais_de_port").Set((double)sales.Shipping);
        Money.WithLabels("frais_stripe").Set((double)sales.PaymentFees);
        Money.WithLabels("collector").Set((double)sales.Kept);
    }
}
