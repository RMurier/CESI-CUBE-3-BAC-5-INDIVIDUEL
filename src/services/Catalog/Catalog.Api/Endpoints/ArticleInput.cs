using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>Ce que le vendeur saisit, à la création comme à la modification. Mêmes limites que le formulaire (article-input.ts).</summary>
public sealed record ArticleInput(string Title, string Description, decimal Price, ParcelSize? ParcelSize, Guid CategoryId, IReadOnlyList<byte[]>? Photos)
{
    public const decimal MaxPrice = 50_000m;
    private const int MaxTitleLength = 200;
    private const int MinDescriptionLength = 10;
    private const int MaxDescriptionLength = 4000;

    public static ArticleInput From(string? title, string? description, decimal price, string? parcelSize, Guid categoryId, IReadOnlyList<byte[]>? photos) =>
        new(title?.Trim() ?? "", description?.Trim() ?? "", price, ParcelSize.Find(parcelSize), categoryId, photos);

    public static bool IsValidPrice(decimal price) => price is > 0m and <= MaxPrice && decimal.Round(price, 2) == price;

    /// <returns>Le message à renvoyer au vendeur, ou null si tout est correct.</returns>
    public async Task<string?> FindErrorAsync(bool photosRequired, CatalogDbContext db, CancellationToken cancellationToken)
    {
        if (Title.Length is 0 or > MaxTitleLength) return $"Donnez un titre de {MaxTitleLength} caractères au maximum.";
        if (Description.Length is < MinDescriptionLength or > MaxDescriptionLength)
        {
            return $"Écrivez une description de {MinDescriptionLength} à {MaxDescriptionLength} caractères.";
        }
        if (!IsValidPrice(Price)) return "Indiquez un prix entre 0,01 € et 50 000 €.";
        if (ParcelSize is null) return "Choisissez une taille de colis.";
        if ((photosRequired || Photos is not null) && ArticlePhotoValidator.Validate(Photos) is { } photoError) return photoError;
        return await db.Categories.AnyAsync(c => c.Id == CategoryId, cancellationToken) ? null : "Catégorie introuvable.";
    }
}
