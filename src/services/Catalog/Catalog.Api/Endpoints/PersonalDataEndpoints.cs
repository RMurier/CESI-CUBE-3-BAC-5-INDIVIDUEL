using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>RGPD : copie des données de la personne connectée, et ce qui empêche encore de supprimer son compte.</summary>
public static class PersonalDataEndpoints
{
    // Une session de paiement expire après 31 min.
    private static readonly TimeSpan PaymentWindow = TimeSpan.FromMinutes(35);

    public static void MapPersonalDataEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/me").RequireAuthorization();
        group.MapGet("/data", GetData);
        group.MapGet("/deletion-blockers", GetDeletionBlockers);
    }

    private static async Task<IResult> GetData(ClaimsPrincipal principal, CatalogDbContext db, CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        List<Order> orders = await db.Orders.AsNoTracking()
            .Where(o => o.BuyerId == userId || o.SellerId == userId).OrderBy(o => o.CreatedAt).ToListAsync(cancellationToken);
        List<Article> articles = await db.Articles.AsNoTracking()
            .Where(a => db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == userId))
            .OrderBy(a => a.SubmittedAt).ToListAsync(cancellationToken);

        return Results.Ok(new
        {
            articles = articles.Select(a => new { a.Title, a.Description, a.Price, Status = a.Status.ToString(), a.SubmittedAt, a.PublishedAt }),
            purchases = orders.Where(o => o.BuyerId == userId)
                .Select(o => new { o.ArticleTitle, o.TotalAmount, Status = OrderResponse.StatusOf(o), o.CreatedAt, o.PaidAt, o.ShippedAt, o.ReceivedAt }),
            sales = orders.Where(o => o.SellerId == userId)
                .Select(o => new { o.ArticleTitle, o.SellerAmount, Status = OrderResponse.StatusOf(o), o.CreatedAt, o.PaidAt, o.ShippedAt, o.ReceivedAt }),
            ratingsGiven = await db.Reviews.Where(r => r.AuthorId == userId).Select(r => new { r.Rating, r.CreatedAt }).ToListAsync(cancellationToken),
            ratingsReceived = await db.Reviews.Where(r => r.SubjectId == userId).Select(r => new { r.Rating, r.CreatedAt }).ToListAsync(cancellationToken),
            offers = await db.Offers.Where(o => o.AuthorId == userId).Select(o => new { o.Amount, Status = o.Status.ToString(), o.CreatedAt }).ToListAsync(cancellationToken),
            hasPayoutAccount = await db.SellerPayoutAccounts.AnyAsync(a => a.SellerId == userId, cancellationToken),
        });
    }

    /// <summary>Supprimer le compte plus tôt ferait perdre un colis ou de l'argent. Appelé par Identity avec le jeton de la personne.</summary>
    private static async Task<IResult> GetDeletionBlockers(
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IPaymentGateway payments,
        ILogger<SellerPayoutAccount> logger,
        CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        DateTimeOffset paymentsSince = DateTimeOffset.UtcNow - PaymentWindow;
        List<string> reasons = [];

        if (await db.Orders.AnyAsync(
            o => (o.BuyerId == userId || o.SellerId == userId) && o.Status == OrderStatus.Pending && o.CreatedAt > paymentsSince,
            cancellationToken))
        {
            reasons.Add("un paiement est en cours");
        }
        if (await db.Orders.AnyAsync(o => o.BuyerId == userId && o.Status == OrderStatus.Paid && o.ReceivedAt == null, cancellationToken))
        {
            reasons.Add("un achat n'est pas encore reçu");
        }
        if (await db.Orders.AnyAsync(
            o => o.SellerId == userId && o.Status == OrderStatus.Paid && (o.ReceivedAt == null || o.TransferId == null), cancellationToken))
        {
            reasons.Add("une vente n'est pas terminée");
        }

        if (await db.SellerPayoutAccounts.FindAsync([userId], cancellationToken) is { } account)
        {
            try
            {
                SellerWallet wallet = await payments.GetSellerWalletAsync(account.StripeAccountId, cancellationToken);
                // Moins de 1 € ne peut pas être viré : ce reliquat ne doit pas bloquer la suppression.
                if (wallet.Available >= 1m || wallet.Pending > 0m || wallet.Payouts.Any(p => p.State == SellerPayoutState.InProgress))
                {
                    reasons.Add("il reste de l'argent dans votre portefeuille ou un virement est en cours");
                }
            }
            catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
            {
                return PayoutEndpoints.PaymentFailure(ex, logger);
            }
        }

        return Results.Ok(new DeletionBlockersResponse(reasons));
    }

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

public sealed record DeletionBlockersResponse(IReadOnlyList<string> Reasons);
