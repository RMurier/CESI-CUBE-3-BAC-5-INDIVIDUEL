using System.Text;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Unit")]
public sealed class EmailConfirmationPageTests
{
    private const string HomeUrl = "https://dev.collector.example";

    [Fact]
    public async Task Confirmed_page_is_utf8_and_links_back_to_the_home_page()
    {
        (HttpResponse response, string html) = await ExecuteAsync(EmailConfirmationPage.Confirmed(HomeUrl));

        Assert.Equal(StatusCodes.Status200OK, response.StatusCode);
        Assert.Equal("text/html; charset=utf-8", response.ContentType);
        Assert.Contains("Adresse email confirmée", html);
        Assert.Contains($"class=\"button\" href=\"{HomeUrl}\"", html);
    }

    [Fact]
    public async Task Invalid_page_keeps_the_400_status_and_links_back_to_the_home_page()
    {
        (HttpResponse response, string html) = await ExecuteAsync(EmailConfirmationPage.Invalid(HomeUrl));

        Assert.Equal(StatusCodes.Status400BadRequest, response.StatusCode);
        Assert.Equal("text/html; charset=utf-8", response.ContentType);
        Assert.Contains("Lien invalide ou expiré", html);
        Assert.Contains($"class=\"button\" href=\"{HomeUrl}\"", html);
    }

    private static async Task<(HttpResponse Response, string Html)> ExecuteAsync(IResult result)
    {
        using MemoryStream body = new();
        DefaultHttpContext context = new()
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        context.Response.Body = body;
        await result.ExecuteAsync(context);
        return (context.Response, Encoding.UTF8.GetString(body.ToArray()));
    }
}
