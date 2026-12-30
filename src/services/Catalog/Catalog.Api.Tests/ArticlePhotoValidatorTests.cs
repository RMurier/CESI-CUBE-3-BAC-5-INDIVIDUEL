using System.Text;
using Catalog.Api.Domain;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Unit")]
public sealed class ArticlePhotoValidatorTests
{
    [Fact]
    public void One_to_five_supported_photos_are_accepted()
    {
        byte[] webp = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 1];

        Assert.Null(ArticlePhotoValidator.Validate([TestPhotos.Png]));
        Assert.Null(ArticlePhotoValidator.Validate([TestPhotos.Png, TestPhotos.Jpeg, webp, TestPhotos.Png, TestPhotos.Png]));
    }

    [Fact]
    public void An_article_without_a_photo_is_rejected()
    {
        Assert.NotNull(ArticlePhotoValidator.Validate(null));
        Assert.NotNull(ArticlePhotoValidator.Validate([]));
    }

    [Fact]
    public void More_than_five_photos_are_rejected() =>
        Assert.NotNull(ArticlePhotoValidator.Validate([.. Enumerable.Repeat(TestPhotos.Png, 6)]));

    [Fact]
    public void A_photo_over_the_size_limit_is_rejected()
    {
        byte[] atLimit = new byte[ArticlePhoto.MaxBytes];
        TestPhotos.Png.CopyTo(atLimit, 0);
        byte[] overLimit = new byte[ArticlePhoto.MaxBytes + 1];
        TestPhotos.Png.CopyTo(overLimit, 0);

        Assert.Null(ArticlePhotoValidator.Validate([atLimit]));
        Assert.NotNull(ArticlePhotoValidator.Validate([overLimit]));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")]
    [InlineData("<html></html>")]
    [InlineData("RIFF1234WAVE")]
    [InlineData("")]
    public void Content_that_is_not_a_supported_image_is_rejected(string content) =>
        Assert.NotNull(ArticlePhotoValidator.Validate([TestPhotos.Png, Encoding.UTF8.GetBytes(content)]));

    [Fact]
    public void A_null_photo_is_rejected() => Assert.NotNull(ArticlePhotoValidator.Validate([null!]));
}
