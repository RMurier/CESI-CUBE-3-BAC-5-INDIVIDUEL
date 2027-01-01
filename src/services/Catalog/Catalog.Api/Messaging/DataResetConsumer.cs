using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;

namespace Catalog.Api.Messaging;

/// <summary>Efface toutes les données du service. Enregistré seulement si <c>DataReset:Enabled</c> est activé (dev).</summary>
public sealed class DataResetConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<DataResetConsumer> logger)
    : RabbitMqConsumer<DataResetRequestedEvent>(options, "catalog.data-reset", scopeFactory, logger)
{
    protected override async Task HandleAsync(DataResetRequestedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        CatalogDbContext db = scopedServices.GetRequiredService<CatalogDbContext>();
        // Ferme les paiements ouverts : sinon quelqu'un pourrait payer une commande qui n'existe plus.
        List<Guid> reserved = await db.Orders.Where(o => o.Status == OrderStatus.Pending).Select(o => o.ArticleId).ToListAsync(cancellationToken);
        await scopedServices.GetRequiredService<PendingOrderCanceller>().CancelForArticlesAsync(reserved, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        // Les photos partent avec les articles (suppression en cascade).
        await db.Offers.ExecuteDeleteAsync(cancellationToken);
        await db.Reviews.ExecuteDeleteAsync(cancellationToken);
        await db.Orders.ExecuteDeleteAsync(cancellationToken);
        await db.Articles.ExecuteDeleteAsync(cancellationToken);
        await db.Shops.ExecuteDeleteAsync(cancellationToken);
        await db.Categories.ExecuteDeleteAsync(cancellationToken);
        await db.SellerPayoutAccounts.ExecuteDeleteAsync(cancellationToken);
        await db.DeletedUsers.ExecuteDeleteAsync(cancellationToken);
    }
}
