using Catalog.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Infrastructure;

/// <summary>Filtres du catalogue, cumulables. Un filtre absent ne limite rien.</summary>
/// <param name="Q">Mots cherchés dans le titre et la description, tous exigés, sans tenir compte des accents ni des majuscules.</param>
public sealed record ArticleSearch(Guid? CategoryId, string? Q, decimal? MinPrice, decimal? MaxPrice)
{
    private const string IgnoreCaseAndAccents = "Latin1_General_CI_AI";
    /// <summary>Plus grand prix que la colonne decimal(10,2) accepte : au-delà, SQL Server refuse la requête.</summary>
    private const decimal PriceLimit = 99_999_999.99m;

    private const int MaxKeywords = 20;
    private const int MaxWords = 6;
    private const int MaxLength = 100;

    public IReadOnlyList<string> Words() =>
        (Q is { Length: > MaxLength } ? Q[..MaxLength] : Q ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(MaxWords).ToList();

    /// <summary>Articles dont le titre, la description ou la catégorie contient au moins un des mots-clés.</summary>
    public static IQueryable<Article> Recommended(CatalogDbContext db, IReadOnlyCollection<string> keywords)
    {
        string[] words = keywords.Select(k => k.Trim()).Where(k => k.Length is > 1 and <= MaxLength).Distinct().Take(MaxKeywords).ToArray();
        return db.Articles.Where(a => a.Status == ArticleStatus.Published && words.Any(word =>
            EF.Functions.Collate(a.Title, IgnoreCaseAndAccents).Contains(word)
            || EF.Functions.Collate(a.Description, IgnoreCaseAndAccents).Contains(word)
            || db.Categories.Any(c => c.Id == a.CategoryId && EF.Functions.Collate(c.Name, IgnoreCaseAndAccents).Contains(word))));
    }

    public IQueryable<Article> Apply(IQueryable<Article> articles)
    {
        if (CategoryId is not null) articles = articles.Where(a => a.CategoryId == CategoryId);
        if (MinPrice is not null)
        {
            decimal min = Math.Clamp(MinPrice.Value, 0m, PriceLimit);
            articles = articles.Where(a => a.Price >= min);
        }
        if (MaxPrice is not null)
        {
            decimal max = Math.Clamp(MaxPrice.Value, 0m, PriceLimit);
            articles = articles.Where(a => a.Price <= max);
        }
        foreach (string word in Words())
        {
            articles = articles.Where(a =>
                EF.Functions.Collate(a.Title, IgnoreCaseAndAccents).Contains(word)
                || EF.Functions.Collate(a.Description, IgnoreCaseAndAccents).Contains(word));
        }
        return articles;
    }
}
