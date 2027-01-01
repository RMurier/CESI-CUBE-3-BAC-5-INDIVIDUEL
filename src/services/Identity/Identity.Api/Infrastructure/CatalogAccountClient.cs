namespace Identity.Api.Infrastructure;

/// <summary>Catalog sait si une commande ou de l'argent interdit encore de supprimer un compte.</summary>
public interface ICatalogAccountClient
{
    /// <param name="authorization">En-tête Authorization de la personne : Catalog ne répond que pour elle.</param>
    Task<IReadOnlyList<string>> GetDeletionBlockersAsync(string authorization, CancellationToken cancellationToken);
}

public sealed class CatalogAccountClient(HttpClient http) : ICatalogAccountClient
{
    public async Task<IReadOnlyList<string>> GetDeletionBlockersAsync(string authorization, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri("me/deletion-blockers", UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DeletionBlockers>(cancellationToken))?.Reasons
            ?? throw new HttpRequestException("Réponse de Catalog illisible.");
    }

    private sealed record DeletionBlockers(IReadOnlyList<string>? Reasons);
}
