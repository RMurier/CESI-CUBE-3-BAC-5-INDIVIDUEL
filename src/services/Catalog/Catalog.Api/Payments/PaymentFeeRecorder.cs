using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Payments;

/// <summary>
/// Garde sur la commande les frais pris par le prestataire de paiement, pour savoir ce qui reste vraiment à
/// Collector. Information de suivi : un échec ou une lenteur ne gêne ni l'acheteur ni le vendeur.
/// </summary>
public sealed class PaymentFeeRecorder(CatalogDbContext db, IPaymentGateway payments, ILogger<PaymentFeeRecorder> logger)
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(5);

    /// <summary>Enregistre les frais de cette commande, puis ceux d'une ancienne commande qui n'en a pas encore.</summary>
    public async Task RecordAsync(Guid orderId)
    {
        using CancellationTokenSource timeout = new(Budget);
        IQueryable<Order> missing = db.Orders.Where(o => o.Status == OrderStatus.Paid && o.PaymentFee == null && o.CheckoutSessionId != null);

        await TryRecordAsync(missing.Where(o => o.Id == orderId), timeout.Token);
        // Au hasard : une commande dont les frais sont introuvables ne bloque pas les autres.
        await TryRecordAsync(missing.Where(o => o.Id != orderId).OrderBy(_ => EF.Functions.Random()), timeout.Token);
    }

    private async Task TryRecordAsync(IQueryable<Order> orders, CancellationToken cancellationToken)
    {
        try
        {
            Order? order = await orders.FirstOrDefaultAsync(cancellationToken);
            if (order is null) return;
            order.PaymentFee = await payments.GetPaymentFeeAsync(order.CheckoutSessionId!, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Frais de paiement non enregistrés, nouvel essai lors d'une prochaine vente");
        }
    }
}
