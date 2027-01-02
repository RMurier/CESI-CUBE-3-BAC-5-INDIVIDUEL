using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Catalog.Api.Endpoints;

/// <summary>Le vendeur modifie ou retire son article.</summary>
public static class MyArticleEndpoints
{
    public const decimal MaxPrice = 50_000m;
    private const int MaxTitleLength = 200;
    private const int MinDescriptionLength = 10;
    private const int MaxDescriptionLength = 4000;
    private const string BeingBought = "Un acheteur est en train de payer cet article, ou vient de l'acheter.";

    public static void MapMyArticleEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut("/articles/{id:guid}", Update).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapDelete("/articles/{id:guid}", Withdraw).RequireAuthorization();
    }

    public static bool IsValidPrice(decimal price) => price is > 0m and <= MaxPrice && decimal.Round(price, 2) == price;

    /// <summary>
    /// Un texte, une catégorie ou des photos modifiés repassent par le contrôle automatique : sinon il suffirait de
    /// publier une annonce correcte puis de la changer. Un nouveau prix ou un nouveau colis s'applique tout de suite.
    /// </summary>
    private static async Task<IResult> Update(
        Guid id,
        UpdateArticleRequest request,
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IEventBus eventBus,
        PendingOrderCanceller orders,
        ILogger<Article> logger,
        CancellationToken cancellationToken)
    {
        Article? article = await db.Articles.Include(a => a.Photos.OrderBy(p => p.Position)).SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (article is null or { Status: ArticleStatus.Removed }) return Results.NotFound();
        Guid sellerId = UserId(principal);
        if (!await db.Shops.AnyAsync(s => s.Id == article.ShopId && s.SellerId == sellerId, cancellationToken)) return Results.Forbid();
        if (BlockedBy(article) is { } blocked) return Results.Conflict(new { message = blocked });

        string title = request.Title?.Trim() ?? "";
        string description = request.Description?.Trim() ?? "";
        ParcelSize? parcelSize = ParcelSize.Find(request.ParcelSize);
        if (await FindErrorAsync(request, title, description, parcelSize, db, cancellationToken) is { } error)
        {
            return Results.BadRequest(new { message = error });
        }

        bool review = article.Status is ArticleStatus.Rejected or ArticleStatus.PendingReview || title != article.Title || description != article.Description
            || request.CategoryId != article.CategoryId || request.Photos is not null;
        if (review && await ReleaseOrdersAsync(id, orders, logger, cancellationToken) is { } refusal) return refusal;

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (review && !await ClaimForReviewAsync(id, article.Status, db, cancellationToken))
        {
            return Results.Conflict(new { message = "Cet article vient de changer. Rechargez la page." });
        }

        PriceChangedEvent? priceChange = PriceChange(article, request.Price);
        article.Title = title;
        article.Description = description;
        article.Price = request.Price;
        article.ShippingCost = parcelSize!.ShippingCost;
        article.CategoryId = request.CategoryId;
        ReplacePhotos(article, request.Photos, db);
        if (review)
        {
            article.Status = ArticleStatus.PendingReview;
            article.RejectionReason = null;
            article.ReviewReason = null;
        }
        await db.SaveChangesAsync(cancellationToken);

        // Avant la validation : sans cette annonce, l'article resterait en contrôle pour toujours.
        if (review)
        {
            await eventBus.PublishAsync(
                new ArticleSubmittedEvent(
                    id, article.ShopId, sellerId, title, description, article.Price, article.ShippingCost, DateTimeOffset.UtcNow,
                    [.. article.Photos.Select(p => p.Id)]),
                CancellationToken.None);
        }
        if (priceChange is not null) await eventBus.PublishAsync(priceChange, CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return Results.Ok(article);
    }

    private static string? BlockedBy(Article article) => article switch
    {
        { Status: ArticleStatus.Sold } => "Cet article est vendu.",
        // Le verdict en route porte sur l'ancien contenu : il ne doit pas mettre en ligne le nouveau.
        { Status: ArticleStatus.PendingReview, ReviewReason: null } => "Article en cours de contrôle. Réessayez dans un instant.",
        _ => null,
    };

    /// <summary>Avec l'ancien titre : le nouveau n'a pas encore été contrôlé et part dans des emails.</summary>
    private static PriceChangedEvent? PriceChange(Article article, decimal newPrice) =>
        article.Status == ArticleStatus.Published && article.Price != newPrice
            ? new(article.Id, article.Title, article.Price, newPrice, DateTimeOffset.UtcNow)
            : null;

    /// <summary>Sans nouvelles photos, les actuelles sont gardées.</summary>
    private static void ReplacePhotos(Article article, IReadOnlyList<byte[]>? photos, CatalogDbContext db)
    {
        if (photos is null) return;
        db.RemoveRange(article.Photos);
        article.Photos.Clear();
        db.AddPhotos(article, photos);
    }

    /// <summary>Annule les paiements en attente. Renvoie la réponse à donner si quelqu'un est en train d'acheter.</summary>
    private static async Task<IResult?> ReleaseOrdersAsync(Guid id, PendingOrderCanceller orders, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            return await orders.TryReleaseArticleAsync(id, cancellationToken) ? null : Results.Conflict(new { message = BeingBought });
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PayoutEndpoints.PaymentFailure(ex, logger);
        }
    }

    /// <summary>Conditionnel : ni achat commencé entre-temps, ni article retiré au même instant par un admin.</summary>
    private static async Task<bool> ClaimForReviewAsync(Guid id, ArticleStatus seen, CatalogDbContext db, CancellationToken cancellationToken) =>
        await db.Articles
            // En attente, un seul envoi à la fois : sinon le verdict du premier contenu mettrait en ligne le second.
            .Where(a => a.Id == id && a.Status == seen && (seen != ArticleStatus.PendingReview || a.ReviewReason != null))
            .Where(a => !db.Orders.Any(o => o.ArticleId == id && o.Status != OrderStatus.Cancelled))
            .ExecuteUpdateAsync(
                a => a.SetProperty(x => x.Status, ArticleStatus.PendingReview).SetProperty(x => x.ReviewReason, (string?)null), cancellationToken) > 0;

    private static async Task<string?> FindErrorAsync(
        UpdateArticleRequest request, string title, string description, ParcelSize? parcelSize, CatalogDbContext db, CancellationToken cancellationToken)
    {
        if (title.Length is 0 or > MaxTitleLength) return $"Donnez un titre de {MaxTitleLength} caractères au maximum.";
        if (description.Length is < MinDescriptionLength or > MaxDescriptionLength)
        {
            return $"Écrivez une description de {MinDescriptionLength} à {MaxDescriptionLength} caractères.";
        }
        if (!IsValidPrice(request.Price)) return "Indiquez un prix entre 0,01 € et 50 000 €.";
        if (parcelSize is null) return "Choisissez une taille de colis.";
        if (request.Photos is not null && ArticlePhotoValidator.Validate(request.Photos) is { } photoError) return photoError;
        return await db.Categories.AnyAsync(c => c.Id == request.CategoryId, cancellationToken) ? null : "Catégorie introuvable.";
    }

    private static async Task<IResult> Withdraw(
        Guid id, ClaimsPrincipal principal, CatalogDbContext db, PendingOrderCanceller orders, ILogger<Article> logger, CancellationToken cancellationToken)
    {
        Guid sellerId = UserId(principal);
        bool mine = await db.Articles.AnyAsync(
            a => a.Id == id && a.Status != ArticleStatus.Removed && db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == sellerId), cancellationToken);
        if (!mine) return Results.NotFound();
        try
        {
            if (!await orders.TryReleaseArticleAsync(id, cancellationToken)) return Results.Conflict(new { message = BeingBought });
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PayoutEndpoints.PaymentFailure(ex, logger);
        }

        // Conditionnel : un achat lancé au même instant garde l'article.
        int removed = await db.Articles
            .Where(a => a.Id == id && a.Status != ArticleStatus.Sold && !db.Orders.Any(o => o.ArticleId == id && o.Status != OrderStatus.Cancelled))
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.Status, ArticleStatus.Removed), cancellationToken);
        return removed == 1 ? Results.NoContent() : Results.Conflict(new { message = BeingBought });
    }

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

/// <param name="Photos">Absent : les photos actuelles sont gardées. Sinon elles les remplacent toutes.</param>
public sealed record UpdateArticleRequest(
    string? Title, string? Description, decimal Price, string? ParcelSize, Guid CategoryId, IReadOnlyList<byte[]>? Photos = null);
