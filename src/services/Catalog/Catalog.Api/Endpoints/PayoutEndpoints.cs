using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;

namespace Catalog.Api.Endpoints;

/// <summary>Compte de paiement du vendeur, saisi sur le site : prérequis pour recevoir le net d'une vente.</summary>
public static class PayoutEndpoints
{
    public static void MapPayoutEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/seller/payout-account").RequireAuthorization(policy => policy.RequireRole("Seller"));

        group.MapGet("/", GetStatus);
        group.MapPut("/", Save).AddEndpointFilter<ActiveAccountFilter>();
    }

    /// <summary>État relu chez Stripe à chaque affichage : une nouvelle demande peut arriver après l'activation.</summary>
    private static async Task<IResult> GetStatus(
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IPaymentGateway payments,
        ILogger<SellerPayoutAccount> logger,
        CancellationToken cancellationToken)
    {
        try
        {
            SellerPayoutAccount? account = await db.SellerPayoutAccounts.FindAsync([SellerId(principal)], cancellationToken);
            return Results.Ok(await StatusAsync(db, payments, account, cancellationToken));
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PaymentFailure(ex, logger);
        }
    }

    /// <summary>Reçoit uniquement des jetons Stripe, jamais l'identité ni l'IBAN en clair.</summary>
    private static async Task<IResult> Save(
        SellerAccountTokens tokens,
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IPaymentGateway payments,
        ILogger<SellerPayoutAccount> logger,
        CancellationToken cancellationToken)
    {
        bool hasIdentity = !string.IsNullOrWhiteSpace(tokens.AccountToken);
        bool hasBankAccount = !string.IsNullOrWhiteSpace(tokens.BankAccountToken);
        SellerPayoutAccount? account = await db.SellerPayoutAccounts.FindAsync([SellerId(principal)], cancellationToken);
        if (account is null ? !(hasIdentity && hasBankAccount) : !(hasIdentity || hasBankAccount))
        {
            return Results.BadRequest(new { message = "Vos informations et votre RIB sont nécessaires." });
        }

        SellerAccountTokens provided = new(hasIdentity ? tokens.AccountToken : null, hasBankAccount ? tokens.BankAccountToken : null);
        try
        {
            if (account is null)
            {
                Guid sellerId = SellerId(principal);
                account = new SellerPayoutAccount
                {
                    SellerId = sellerId,
                    StripeAccountId = await payments.CreateSellerAccountAsync(sellerId, provided, cancellationToken),
                };
                db.SellerPayoutAccounts.Add(account);
                await db.SaveChangesAsync(CancellationToken.None);
            }
            else
            {
                await payments.UpdateSellerAccountAsync(account.StripeAccountId, provided, cancellationToken);
            }

            return Results.Ok(await StatusAsync(db, payments, account, cancellationToken));
        }
        catch (PaymentProviderException ex) when (ex.Refused)
        {
            logger.LogWarning(ex, "Informations de paiement du vendeur refusées");
            return Results.UnprocessableEntity(new { message = "Vos informations n'ont pas été acceptées. Vérifiez-les, puis réessayez." });
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PaymentFailure(ex, logger);
        }
    }

    /// <summary>Renvoie le compte du vendeur s'il peut recevoir des transferts (en relisant Stripe si besoin), sinon null.</summary>
    public static async Task<SellerPayoutAccount?> GetReadyAccountAsync(
        CatalogDbContext db, IPaymentGateway payments, Guid sellerId, CancellationToken cancellationToken)
    {
        SellerPayoutAccount? account = await db.SellerPayoutAccounts.FindAsync([sellerId], cancellationToken);
        if (account is null) return null;
        if (!account.Ready) await StatusAsync(db, payments, account, cancellationToken);
        return account.Ready ? account : null;
    }

    /// <summary>Réponse commune quand le prestataire est absent (503) ou en échec (502).</summary>
    public static IResult PaymentFailure(Exception exception, ILogger logger)
    {
        bool notConfigured = exception is PaymentsNotConfiguredException;
        logger.LogWarning(exception, "Paiement indisponible");
        return Results.Json(
            new
            {
                message = notConfigured
                    ? "Le paiement n'est pas disponible pour le moment."
                    : "Le service de paiement ne répond pas. Réessayez dans un instant.",
            },
            statusCode: notConfigured ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status502BadGateway);
    }

    private static async Task<PayoutStatusResponse> StatusAsync(
        CatalogDbContext db, IPaymentGateway payments, SellerPayoutAccount? account, CancellationToken cancellationToken)
    {
        if (account is null) return new PayoutStatusResponse("None", payments.PublishableKey);

        SellerAccountStatus? status = await payments.GetSellerAccountStatusAsync(account.StripeAccountId, cancellationToken);
        if (status is null)
        {
            // Ancien format inutilisable sur le site : on l'oublie, le vendeur repart de zéro.
            db.SellerPayoutAccounts.Remove(account);
            account.Ready = false;
            await db.SaveChangesAsync(cancellationToken);
            return new PayoutStatusResponse("None", payments.PublishableKey);
        }

        account.Ready = status.CanReceiveFunds;
        await db.SaveChangesAsync(cancellationToken);
        return new PayoutStatusResponse(status.State.ToString(), payments.PublishableKey);
    }

    private static Guid SellerId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

/// <param name="State">None, Incomplete, DocumentRequired, AddressProofRequired, Verifying ou Ready.</param>
/// <param name="PublishableKey">Clé publique utilisée par le navigateur pour créer les jetons.</param>
public sealed record PayoutStatusResponse(string State, string PublishableKey);
