using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>L'acheteur note le vendeur et le vendeur note l'acheteur, une fois le colis reçu.</summary>
public static class ReviewEndpoints
{
    public static void MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/orders/{id:guid}/review", GetReview).RequireAuthorization();
        app.MapPost("/orders/{id:guid}/review", CreateReview).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapGet("/me/rating", async (ClaimsPrincipal principal, CatalogDbContext db, CancellationToken cancellationToken) =>
            Results.Ok(await ReadReputationAsync(db, UserId(principal), cancellationToken))).RequireAuthorization();
    }

    /// <summary>Moyenne arrondie à un chiffre après la virgule, null sans aucune note.</summary>
    public static async Task<Reputation> ReadReputationAsync(CatalogDbContext db, Guid userId, CancellationToken cancellationToken)
    {
        IQueryable<Review> received = db.Reviews.Where(r => r.SubjectId == userId);
        int count = await received.CountAsync(cancellationToken);
        double? average = count == 0 ? null : await received.AverageAsync(r => (double?)r.Rating, cancellationToken);
        return new Reputation(average is null ? null : Math.Round(average.Value, 1, MidpointRounding.AwayFromZero), count);
    }

    private static async Task<IResult> GetReview(Guid id, ClaimsPrincipal principal, CatalogDbContext db, CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Order? order = await FindAsync(db, id, userId, cancellationToken);
        if (order is null) return Results.NotFound();

        int? mine = await db.Reviews.Where(r => r.OrderId == id && r.AuthorId == userId).Select(r => (int?)r.Rating).SingleOrDefaultAsync(cancellationToken);
        return Results.Ok(new OrderReviewResponse(mine, await ReadReputationAsync(db, OtherOf(order, userId), cancellationToken)));
    }

    private static async Task<IResult> CreateReview(
        Guid id, CreateReviewRequest request, ClaimsPrincipal principal, CatalogDbContext db, CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Order? order = await FindAsync(db, id, userId, cancellationToken);
        if (order is null) return Results.NotFound();
        if (order.ReceivedAt is null) return Results.Conflict(new { message = "Vous pourrez noter une fois le colis reçu." });
        if (request.Rating is < Review.Min or > Review.Max) return Results.BadRequest(new { message = "Donnez une note de 1 à 5." });

        Guid subjectId = OtherOf(order, userId);
        if (await db.DeletedUsers.AnyAsync(u => u.UserId == subjectId, cancellationToken))
        {
            return Results.Conflict(new { message = "Ce compte a été supprimé." });
        }
        db.Reviews.Add(new Review { OrderId = id, AuthorId = userId, SubjectId = subjectId, Rating = request.Rating });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Results.Conflict(new { message = "Vous avez déjà donné votre note." });
        }
        return Results.Ok(new OrderReviewResponse(request.Rating, await ReadReputationAsync(db, subjectId, cancellationToken)));
    }

    private static Task<Order?> FindAsync(CatalogDbContext db, Guid id, Guid userId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && (o.BuyerId == userId || o.SellerId == userId), cancellationToken);

    private static Guid OtherOf(Order order, Guid userId) => order.BuyerId == userId ? order.SellerId : order.BuyerId;

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

public sealed record CreateReviewRequest(int Rating);

public sealed record Reputation(double? Average, int Count);

/// <param name="Mine">Note déjà donnée par l'appelant, null sinon.</param>
/// <param name="Other">Réputation de l'autre personne de la commande.</param>
public sealed record OrderReviewResponse(int? Mine, Reputation Other);
