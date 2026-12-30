namespace Catalog.Api.Domain;

/// <summary>Photo d'un article, sans ses octets : le catalogue liste les photos sans les charger.</summary>
public sealed class ArticlePhoto
{
    public const int MaxPerArticle = 5;
    public const int MaxBytes = 2 * 1024 * 1024;

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ArticleId { get; init; }

    /// <summary>Ordre d'envoi ; 0 est la photo principale.</summary>
    public required int Position { get; init; }
    public required string ContentType { get; init; }
}

/// <summary>Octets d'une photo, lus uniquement par GET /articles/{id}/photos/{photoId}.</summary>
public sealed class ArticlePhotoContent
{
    public required Guid PhotoId { get; init; }
    public required byte[] Data { get; init; }
}
