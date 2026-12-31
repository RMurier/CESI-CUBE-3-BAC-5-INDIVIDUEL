using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;

namespace Catalog.Api.Payments;

/// <summary>Verse au vendeur l'argent d'une commande reçue. Un échec est réessayé à l'ouverture de son portefeuille.</summary>
public sealed class SellerPaymentReleaser(CatalogDbContext db, IPaymentGateway payments, ILogger<SellerPaymentReleaser> logger)
{
    public async Task TryReleaseAsync(Order order, CancellationToken cancellationToken)
    {
        if (order.ReceivedAt is null || order.TransferId is not null || order.CheckoutSessionId is null) return;

        try
        {
            order.TransferId = order.SellerAmount > 0m
                ? await payments.TransferToSellerAsync(
                    new SellerTransferRequest(order.Id, order.ArticleTitle, order.SellerAccountId, order.SellerAmount, order.CommissionAmount, order.CheckoutSessionId), cancellationToken)
                : Order.NothingToTransfer;
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            logger.LogWarning(ex, "Versement au vendeur non effectué pour la commande {OrderId}, il sera réessayé", order.Id);
        }
    }
}
