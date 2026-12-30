namespace Catalog.Api.Domain;

/// <summary>
/// Contrôle des photos soumises. Le format est lu dans les octets et non dans un type déclaré par le
/// client : un SVG ou un HTML servi depuis notre domaine pourrait exécuter du script.
/// </summary>
public static class ArticlePhotoValidator
{
    /// <returns>Le message d'erreur à renvoyer au vendeur, ou null si les photos sont acceptées.</returns>
    public static string? Validate(IReadOnlyList<byte[]>? photos)
    {
        if (photos is null || photos.Count == 0)
        {
            return "Ajoutez au moins une photo.";
        }

        if (photos.Count > ArticlePhoto.MaxPerArticle)
        {
            return $"{ArticlePhoto.MaxPerArticle} photos au maximum.";
        }

        if (photos.Any(photo => photo?.Length > ArticlePhoto.MaxBytes))
        {
            return $"Une photo ne doit pas dépasser {ArticlePhoto.MaxBytes / (1024 * 1024)} Mo.";
        }

        return photos.Any(photo => DetectContentType(photo) is null)
            ? "Format de photo non pris en charge (JPEG, PNG ou WebP)."
            : null;
    }

    public static string? DetectContentType(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        return data.Length >= 12 && data.StartsWith("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8)
            ? "image/webp"
            : null;
    }
}
