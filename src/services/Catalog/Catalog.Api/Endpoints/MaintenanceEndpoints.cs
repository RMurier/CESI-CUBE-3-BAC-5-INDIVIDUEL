using System.Security.Cryptography;
using System.Text;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>
/// Traitements récurrents pilotés par Airflow (voir infra/airflow/dags). Protégés par une clé partagée
/// (en-tête X-Maintenance-Key, secret Infisical Maintenance__ApiKey) ; absents (404) si la clé n'est pas configurée.
/// </summary>
public static class MaintenanceEndpoints
{
    // Une session de paiement expire après 31 min : au-delà, une commande encore "Pending" est abandonnée.
    private static readonly TimeSpan StalePendingAfter = TimeSpan.FromMinutes(35);

    public static void MapMaintenanceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/internal").AddEndpointFilter(RequireMaintenanceKey);

        // Filet de sécurité si le webhook checkout.session.expired n'est jamais arrivé : libère l'article.
        group.MapPost("/maintenance/expire-pending-orders", async (
            CatalogDbContext db,
            PendingOrderCanceller canceller,
            ILogger<PendingOrderCanceller> logger,
            CancellationToken cancellationToken) =>
        {
            DateTimeOffset cutoff = DateTimeOffset.UtcNow - StalePendingAfter;
            List<Order> stale = await db.Orders.Where(o => o.Status == OrderStatus.Pending && o.CreatedAt < cutoff).ToListAsync(cancellationToken);
            int cancelled = 0;
            foreach (Order order in stale)
            {
                try
                {
                    if (await canceller.TryCancelAsync(order, cancellationToken)) cancelled++;
                }
                catch (PaymentProviderException ex)
                {
                    // Stripe injoignable : la commande reste en attente, le prochain passage réessaiera.
                    logger.LogWarning(ex, "Commande {OrderId} non annulée", order.Id);
                }
            }
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(new { cancelled });
        });

        // Moderation contrôle les photos avant la mise en ligne.
        group.MapGet("/articles/{articleId:guid}/photos/{photoId:guid}", ArticlePhotoEndpoints.ServeForReviewAsync);

        // Rapprochement : commissions encaissées sur une période (contrôle comptable quotidien).
        group.MapGet("/reports/commissions", async (DateTimeOffset from, DateTimeOffset to, CatalogDbContext db, CancellationToken cancellationToken) =>
        {
            List<Order> paid = await db.Orders.AsNoTracking()
                .Where(o => o.Status == OrderStatus.Paid && o.PaidAt >= from && o.PaidAt < to)
                .ToListAsync(cancellationToken);
            var total = paid.Sum(o => o.ItemPrice + o.ShippingCost);
            var commission = paid.Sum(o => o.CommissionAmount);
            return Results.Ok(new { from, to, orders = paid.Count, totalAmount = total, commissionAmount = commission, shippingAmount = paid.Sum(o => o.ShippingCost), sellerAmount = paid.Sum(o => o.SellerAmount) });
        });
    }

    private static async ValueTask<object?> RequireMaintenanceKey(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Maintenance:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected)) return Results.NotFound();

        var provided = context.HttpContext.Request.Headers["X-Maintenance-Key"].ToString();
        // Comparaison à temps constant : ne pas laisser fuiter la clé par le temps de réponse.
        var ok = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
        return ok ? await next(context) : Results.Unauthorized();
    }
}
