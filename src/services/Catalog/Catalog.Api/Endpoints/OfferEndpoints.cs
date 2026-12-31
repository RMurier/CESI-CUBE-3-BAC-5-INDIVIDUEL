using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Catalog.Api.Endpoints;

/// <summary>Négociation du prix d'un article entre un acheteur et le vendeur, montrée dans leur conversation.</summary>
public static class OfferEndpoints
{
    private const string AlreadyAnswered = "Cette offre n'est plus en attente.";

    public static void MapOfferEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/articles/{id:guid}/offer", GetLatest).RequireAuthorization();
        app.MapPost("/articles/{id:guid}/offers", Create).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapPost("/offers/{id:guid}/accept", Accept).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapPost("/offers/{id:guid}/refuse", (Guid id, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus) =>
            AnswerAsync(id, OfferStatus.Refused, principal, db, eventBus)).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
    }

    /// <summary>Prix de l'article pour cet acheteur : celui de son offre acceptée, sauf si le vendeur a baissé le prix entre-temps.</summary>
    public static async Task<decimal> PriceForAsync(CatalogDbContext db, Article article, Guid buyerId, CancellationToken cancellationToken)
    {
        decimal? accepted = await db.Offers
            .Where(o => o.ArticleId == article.Id && o.BuyerId == buyerId && o.Status == OfferStatus.Accepted)
            .Select(o => (decimal?)o.Amount).SingleOrDefaultAsync(cancellationToken);
        return accepted is null ? article.Price : Math.Min(article.Price, accepted.Value);
    }

    /// <summary>Dernière offre entre l'appelant et l'autre personne. Le vendeur précise de quel acheteur il parle.</summary>
    private static async Task<IResult> GetLatest(Guid id, Guid? buyerId, ClaimsPrincipal principal, CatalogDbContext db, CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Guid buyer = buyerId ?? userId;
        Offer? offer = await db.Offers.AsNoTracking()
            .Where(o => o.ArticleId == id && o.BuyerId == buyer && (o.BuyerId == userId || o.SellerId == userId))
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return Results.Ok(new LatestOfferResponse(offer is null ? null : OfferResponse.From(offer, userId)));
    }

    /// <summary>L'acheteur propose un prix ; le vendeur ne peut que répondre à un acheteur qui a déjà fait une offre.</summary>
    private static async Task<IResult> Create(
        Guid id, CreateOfferRequest request, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus, CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Article? article = await db.Articles.FindAsync([id], cancellationToken);
        if (article is null or { Status: ArticleStatus.Removed }) return Results.NotFound();
        if (article.Status != ArticleStatus.Published) return Results.Conflict(new { message = "Cet article n'est plus disponible." });

        Guid sellerId = await db.Shops.Where(s => s.Id == article.ShopId).Select(s => s.SellerId).SingleAsync(cancellationToken);
        Guid buyerId = userId;
        if (userId == sellerId)
        {
            if (request.BuyerId is not { } target || !await db.Offers.AnyAsync(o => o.ArticleId == id && o.BuyerId == target, cancellationToken))
            {
                return Results.BadRequest(new { message = "Attendez une première offre de l'acheteur." });
            }
            buyerId = target;
        }

        decimal amount = request.Amount;
        if (amount < Offer.MinAmount || amount >= article.Price || decimal.Round(amount, 2) != amount)
        {
            return Results.BadRequest(new { message = "Proposez au moins 1 €, et moins que le prix affiché." });
        }
        if (await db.Offers.AnyAsync(o => o.ArticleId == id && o.BuyerId == buyerId && o.Status == OfferStatus.Accepted, cancellationToken))
        {
            return Results.Conflict(new { message = "Vous êtes déjà d'accord sur un prix." });
        }

        Offer offer = new() { ArticleId = id, BuyerId = buyerId, SellerId = sellerId, AuthorId = userId, Amount = amount };
        // L'annonce part avant la validation : sans elle, l'offre n'apparaîtrait jamais dans la conversation.
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Offers.Where(o => o.ArticleId == id && o.BuyerId == buyerId && o.Status == OfferStatus.Pending)
            .ExecuteUpdateAsync(o => o.SetProperty(x => x.Status, OfferStatus.Replaced), cancellationToken);
        db.Offers.Add(offer);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Results.Conflict(new { message = "Une autre offre vient d'être faite. Rechargez la page." });
        }
        await eventBus.PublishAsync(Changed(offer, article.Title, userId), CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return Results.Ok(OfferResponse.From(offer, userId));
    }

    private static async Task<IResult> Accept(
        Guid id,
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IEventBus eventBus,
        PendingOrderCanceller canceller,
        ILogger<Offer> logger,
        CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Offer? offer = await db.Offers.AsNoTracking().SingleOrDefaultAsync(
            o => o.Id == id && o.Status == OfferStatus.Pending && o.AuthorId != userId && (o.BuyerId == userId || o.SellerId == userId), cancellationToken);
        // Un paiement ouvert avant l'accord ferait encore payer l'ancien prix : il est fermé d'abord.
        Order? open = offer is null ? null : await db.Orders.SingleOrDefaultAsync(
            o => o.ArticleId == offer.ArticleId && o.BuyerId == offer.BuyerId && o.Status == OrderStatus.Pending && o.ItemPrice > offer.Amount, cancellationToken);
        if (open is not null)
        {
            try
            {
                if (!await canceller.TryCancelAsync(open, cancellationToken))
                {
                    return Results.Conflict(new { message = "Cet article vient d'être acheté." });
                }
                await db.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
            {
                return PayoutEndpoints.PaymentFailure(ex, logger);
            }
        }

        return await AnswerAsync(id, OfferStatus.Accepted, principal, db, eventBus);
    }

    private static async Task<IResult> AnswerAsync(Guid id, OfferStatus answer, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus)
    {
        Guid userId = UserId(principal);
        Offer? offer = await db.Offers.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && (o.BuyerId == userId || o.SellerId == userId));
        if (offer is null) return Results.NotFound();
        if (offer.AuthorId == userId) return Results.Conflict(new { message = "C'est à l'autre personne de répondre." });

        Article? article = await db.Articles.FindAsync(offer.ArticleId);
        if (article is not { Status: ArticleStatus.Published }) return Results.Conflict(new { message = "Cet article n'est plus disponible." });

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync();
        // Mise à jour conditionnelle : ni double réponse, ni réponse à une offre remplacée au même instant.
        int updated = await db.Offers.Where(o => o.Id == id && o.Status == OfferStatus.Pending)
            .ExecuteUpdateAsync(o => o.SetProperty(x => x.Status, answer));
        if (updated == 0) return Results.Conflict(new { message = AlreadyAnswered });

        offer.Status = answer;
        await eventBus.PublishAsync(Changed(offer, article.Title, userId), CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return Results.Ok(OfferResponse.From(offer, userId));
    }

    private static OfferChangedEvent Changed(Offer offer, string title, Guid actorId) =>
        new(offer.Id, offer.ArticleId, title, offer.BuyerId, offer.SellerId, actorId, offer.Amount, offer.Status.ToString());

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

/// <param name="BuyerId">Renseigné par le vendeur qui répond avec un autre prix.</param>
public sealed record CreateOfferRequest(decimal Amount, Guid? BuyerId = null);

/// <param name="Mine">L'appelant a proposé ce prix : c'est à l'autre de répondre.</param>
public sealed record OfferResponse(Guid Id, decimal Amount, string Status, bool Mine, DateTimeOffset CreatedAt)
{
    public static OfferResponse From(Offer o, Guid userId) => new(o.Id, o.Amount, o.Status.ToString(), o.AuthorId == userId, o.CreatedAt);
}

public sealed record LatestOfferResponse(OfferResponse? Offer);
