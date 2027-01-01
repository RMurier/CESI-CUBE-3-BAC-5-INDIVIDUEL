using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Contracts;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>Rangement interne des articles d'un vendeur, voir l'ADR 0033.</summary>
public static class ShopEndpoints
{
    public static void MapShopEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/shops", CreateShop).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapGet("/shops/mine", GetMyShops).RequireAuthorization();
        app.MapGet("/shops/{id:guid}", GetShop);
    }

    private static async Task<IResult> CreateShop(CreateShopRequest request, ClaimsPrincipal principal, CatalogDbContext db)
    {
        var sellerId = Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        var shop = new Shop { SellerId = sellerId, Name = request.Name, Description = request.Description };
        db.Shops.Add(shop);
        await db.SaveChangesAsync();
        return Results.Created($"/shops/{shop.Id}", shop);
    }

    private static async Task<List<MyShopResponse>> GetMyShops(ClaimsPrincipal principal, CatalogDbContext db)
    {
        Guid sellerId = CurrentUserId(principal);
        return await db.Shops
            .Where(s => s.SellerId == sellerId)
            .OrderBy(s => s.CreatedAt)
            .Select(s => new MyShopResponse(s.Id, s.Name, s.Articles.Count(a => a.Status != ArticleStatus.Removed)))
            .ToListAsync();
    }

    private static async Task<IResult> GetShop(Guid id, CatalogDbContext db) =>
        // Public : ni article retiré, ni texte en attente de contrôle ou refusé.
        await db.Shops
            .Include(s => s.Articles.Where(a => a.Status == ArticleStatus.Published || a.Status == ArticleStatus.Sold))
            .ThenInclude(a => a.Photos.OrderBy(p => p.Position))
            .SingleOrDefaultAsync(s => s.Id == id)
            is { } shop ? Results.Ok(shop) : Results.NotFound();

    private static Guid CurrentUserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
