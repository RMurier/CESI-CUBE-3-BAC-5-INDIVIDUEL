using Notification.Api.Infrastructure;
using Xunit;

namespace Notification.Api.Tests;

[Trait("Category", "Unit")]
public sealed class EmailContentTests
{
    private static readonly EmailContent Email = new("Vendu", "Votre article est vendu !", "Premier.\n\nSecond.", "Confirmer", "https://collector.test/commandes/1?a=1&b=2")
    {
        Summary = [("Article", EmailContent.Euros(1234.5m)), ("Vous recevrez", "94,50 €")],
        Note = "Une précision.",
    };

    [Fact]
    public void Both_versions_carry_the_whole_message()
    {
        string html = Email.ToHtml();
        string text = Email.ToPlainText();

        foreach (string expected in new[] { "Votre article est vendu !", "Premier.", "Second.", "Confirmer", "1234,50", "Vous recevrez", "Une précision." })
        {
            Assert.Contains(expected, System.Net.WebUtility.HtmlDecode(html));
            Assert.Contains(expected, text);
        }
        Assert.Contains("https://collector.test/commandes/1?a=1&b=2", text);
        Assert.Contains("href=\"https://collector.test/commandes/1?a=1&amp;b=2\"", html);
    }

    [Fact]
    public void Text_coming_from_a_user_cannot_inject_html()
    {
        string html = (Email with { Title = "<img src=x onerror=alert(1)>" }).ToHtml();

        Assert.DoesNotContain("<img", html);
        Assert.Contains("&lt;img", html);
    }
}
