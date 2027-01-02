using Collector.Contracts.Events;
using Microsoft.Extensions.Logging.Abstractions;
using Moderation.Api.Domain;
using Xunit;

namespace Moderation.Api.Tests;

[Trait("Category", "Unit")]
public sealed class ArticleModeratorTests
{
    private static ArticleSubmittedEvent Article(IReadOnlyList<Guid>? photos, decimal price = 20m) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Figurine", "Une belle description", price, 5m, DateTimeOffset.UtcNow, photos);

    private static Task<ModerationVerdict> EvaluateAsync(ArticleSubmittedEvent article, FakePhotos photos) =>
        new ArticleModerator(photos, photos, NullLogger<ArticleModerator>.Instance).EvaluateAsync(article, CancellationToken.None);

    [Theory]
    [InlineData(0.1, ModerationOutcome.Approved)]
    [InlineData(0.5, ModerationOutcome.NeedsReview)]
    [InlineData(0.95, ModerationOutcome.Rejected)]
    public async Task The_worst_photo_decides(double worst, ModerationOutcome expected)
    {
        FakePhotos photos = new(0.01, worst, 0.02);

        ModerationVerdict verdict = await EvaluateAsync(Article([Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]), photos);

        Assert.Equal(expected, verdict.Outcome);
    }

    [Fact]
    public async Task An_article_whose_photos_cannot_be_checked_never_goes_online_by_itself()
    {
        ModerationVerdict unreadable = await EvaluateAsync(Article([Guid.NewGuid()]), new FakePhotos());
        ModerationVerdict unknown = await EvaluateAsync(Article(null), new FakePhotos(0.01));

        Assert.Equal(ModerationOutcome.NeedsReview, unreadable.Outcome);
        Assert.Equal(ModerationOutcome.NeedsReview, unknown.Outcome);
    }

    [Fact]
    public async Task A_shocking_photo_wins_over_a_doubtful_price()
    {
        ModerationVerdict verdict = await EvaluateAsync(Article([Guid.NewGuid()], price: 100_000m), new FakePhotos(0.99));

        Assert.Equal(ModerationOutcome.Rejected, verdict.Outcome);
    }

    [Fact]
    public async Task A_refused_text_does_not_load_the_photos()
    {
        FakePhotos photos = new(0.01);

        ModerationVerdict verdict = await EvaluateAsync(Article([Guid.NewGuid()], price: 0m), photos);

        Assert.Equal(ModerationOutcome.Rejected, verdict.Outcome);
        Assert.Equal(1, photos.Remaining);
    }

    /// <summary>Un score par photo ; lève une exception quand il n'y en a plus.</summary>
    private sealed class FakePhotos(params double[] scores) : IArticlePhotoSource, IPhotoAnalyzer
    {
        private readonly Queue<double> _scores = new(scores);

        public int Remaining => _scores.Count;

        public Task<byte[]> ReadAsync(Guid articleId, Guid photoId, CancellationToken cancellationToken) => Task.FromResult<byte[]>([1]);

        public double ScoreShockingContent(byte[] photo) => _scores.Dequeue();
    }
}
