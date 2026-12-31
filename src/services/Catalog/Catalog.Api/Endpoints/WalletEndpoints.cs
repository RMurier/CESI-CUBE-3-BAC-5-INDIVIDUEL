using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>
/// Portefeuille du vendeur : l'argent de ses ventes y reste jusqu'à ce qu'il demande un virement vers son RIB.
/// Les soldes viennent toujours du prestataire de paiement, jamais d'un calcul de notre côté.
/// </summary>
public static class WalletEndpoints
{
    private const int MaxSales = 50;

    public static void MapWalletEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/seller/wallet").RequireAuthorization(policy => policy.RequireRole("Seller"));

        group.MapGet("/", GetWallet);
        group.MapPost("/payouts", PayOut);
    }

    private static async Task<IResult> GetWallet(
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IPaymentGateway payments,
        SellerPaymentReleaser releaser,
        ILogger<SellerPayoutAccount> logger,
        CancellationToken cancellationToken)
    {
        Guid sellerId = SellerId(principal);
        List<Order> sales = await db.Orders.Where(o => o.SellerId == sellerId && o.Status == OrderStatus.Paid)
            .OrderByDescending(o => o.PaidAt).ToListAsync(cancellationToken);
        foreach (Order received in sales.Where(o => o.ReceivedAt is not null && o.TransferId is null))
        {
            await releaser.TryReleaseAsync(received, cancellationToken);
        }

        SellerPayoutAccount? account = await db.SellerPayoutAccounts.FindAsync([sellerId], cancellationToken);

        try
        {
            SellerWallet wallet = account is null
                ? new SellerWallet(0m, 0m, [])
                : await payments.GetSellerWalletAsync(account.StripeAccountId, cancellationToken);
            return Results.Ok(new WalletResponse(
                wallet.Available,
                wallet.Pending,
                AwaitingReception: sales.Where(o => o.TransferId is null).Sum(o => o.SellerAmount),
                TotalEarned: sales.Sum(o => o.SellerAmount),
                [.. sales.Take(MaxSales).Select(o => new WalletSale(o.Id, o.ArticleTitle, o.SellerAmount, o.PaidAt ?? o.CreatedAt, OrderResponse.StatusOf(o)))],
                [.. wallet.Payouts.Select(p => new WalletPayout(p.Id, p.Amount, p.State.ToString(), p.CreatedAt, p.ExpectedAt))]));
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PayoutEndpoints.PaymentFailure(ex, logger);
        }
    }

    /// <summary>Vire tout le solde disponible. Un double clic est sans risque : le second ne trouve plus rien à virer.</summary>
    private static async Task<IResult> PayOut(
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IPaymentGateway payments,
        ILogger<SellerPayoutAccount> logger,
        CancellationToken cancellationToken)
    {
        SellerPayoutAccount? account = await db.SellerPayoutAccounts.FindAsync([SellerId(principal)], cancellationToken);
        if (account is null) return Results.Conflict(new { message = "Enregistrez d'abord votre RIB." });

        try
        {
            decimal amount = await payments.PayOutAvailableBalanceAsync(account.StripeAccountId, cancellationToken);
            return amount > 0m
                ? Results.Ok(new PayoutRequestedResponse(amount))
                : Results.Conflict(new { message = "Il faut au moins 1 € disponible pour faire un virement." });
        }
        catch (PaymentProviderException ex) when (ex.Refused)
        {
            logger.LogWarning(ex, "Virement vers le RIB du vendeur refusé");
            return Results.UnprocessableEntity(new { message = "Le virement a été refusé. Vérifiez votre RIB et vos informations, puis réessayez." });
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PayoutEndpoints.PaymentFailure(ex, logger);
        }
    }

    private static Guid SellerId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

/// <param name="Available">Montant que le vendeur peut virer maintenant.</param>
/// <param name="Pending">Argent déjà versé au vendeur, disponible sous quelques jours.</param>
/// <param name="AwaitingReception">Ventes payées, gardées par Collector jusqu'à ce que l'acheteur confirme la réception.</param>
/// <param name="TotalEarned">Total net gagné depuis le début, hors frais de port, commission déduite.</param>
public sealed record WalletResponse(
    decimal Available, decimal Pending, decimal AwaitingReception, decimal TotalEarned, IReadOnlyList<WalletSale> Sales, IReadOnlyList<WalletPayout> Payouts);

public sealed record WalletSale(Guid OrderId, string ArticleTitle, decimal Amount, DateTimeOffset PaidAt, string Status);

/// <param name="State">InProgress, Paid ou Failed.</param>
public sealed record WalletPayout(string Id, decimal Amount, string State, DateTimeOffset CreatedAt, DateTimeOffset ExpectedAt);

public sealed record PayoutRequestedResponse(decimal Amount);
