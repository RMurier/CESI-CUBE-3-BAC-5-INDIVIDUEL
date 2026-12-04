using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Unit")]
public sealed class AdminOptionsTests
{
    [Theory]
    [InlineData("admin@collector.shop", true)]
    [InlineData("ADMIN@collector.shop", true)]
    [InlineData("autre@collector.shop", true)]
    [InlineData("inconnu@collector.shop", false)]
    public void Recognizes_emails_from_a_comma_or_semicolon_separated_list(string email, bool expected)
    {
        AdminOptions options = new() { Emails = " admin@collector.shop ; autre@collector.shop,  " };

        Assert.Equal(expected, options.IsAdminEmail(email));
    }

    [Fact]
    public void Without_configuration_nobody_is_admin()
    {
        AdminOptions options = new();

        Assert.False(options.IsAdminEmail("admin@collector.shop"));
    }

    [Fact]
    public void ApplyTo_grants_the_role_once_and_reports_the_change()
    {
        AdminOptions options = new() { Emails = "admin@collector.shop" };
        User user = new() { Email = "admin@collector.shop", DisplayName = "Admin", PasswordHash = "x" };

        Assert.True(options.ApplyTo(user));
        Assert.True(user.IsAdmin);
        Assert.False(options.ApplyTo(user));
    }
}
