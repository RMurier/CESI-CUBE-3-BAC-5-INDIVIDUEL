using System.Net;

namespace Chat.Api.Infrastructure;

/// <param name="Title">Titre de l'article.</param>
/// <param name="SellerId">Utilisateur vendeur.</param>
/// <param name="ShopName">Nom de la boutique, affiché à l'acheteur.</param>
public sealed record ArticleSeller(string Title, Guid SellerId, string ShopName);

/// <summary>Catalog est seul à savoir qui vend un article : le navigateur ne peut pas l'indiquer lui-même.</summary>
public interface ICatalogClient
{
    /// <summary>Renvoie null si l'article n'existe pas ou n'est pas visible du public.</summary>
    Task<ArticleSeller?> GetArticleSellerAsync(Guid articleId, CancellationToken cancellationToken);
}

public sealed class CatalogClient(HttpClient http) : ICatalogClient
{
    public async Task<ArticleSeller?> GetArticleSellerAsync(Guid articleId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await http.GetAsync(new Uri($"articles/{articleId}/seller", UriKind.Relative), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ArticleSeller>(cancellationToken);
    }
}
