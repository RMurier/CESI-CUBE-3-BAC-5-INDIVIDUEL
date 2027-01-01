using Catalog.Api.Endpoints;
namespace Catalog.Api.Contracts;

public sealed record CreateShopRequest(string Name, string? Description);
public sealed record MyShopResponse(Guid Id, string Name, int ArticleCount);
public sealed record CreateArticleRequest(string Title, string Description, decimal Price, string? ParcelSize, Guid CategoryId,
    // Octets des photos (base64 en JSON), dans l'ordre d'affichage.
    IReadOnlyList<byte[]>? Photos);
public sealed record ArticleSellerResponse(string Title, Guid SellerId, string ShopName, Reputation? Reputation = null);
public sealed record CreateCategoryRequest(string Name);
public sealed record UpdatePriceRequest(decimal NewPrice);
public sealed record CreateOrderRequest(Guid ArticleId);
