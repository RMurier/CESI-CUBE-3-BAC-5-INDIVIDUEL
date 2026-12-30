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
    public void SyncAdminRole_grants_the_role_only_to_a_confirmed_listed_email()
    {
        AdminOptions options = new() { Emails = "admin@collector.shop" };
        User user = new() { Email = "admin@collector.shop", DisplayName = "Admin", PasswordHash = "x" };

        Assert.False(options.SyncAdminRole(user));
        Assert.False(user.IsAdmin);

        user.IsEmailConfirmed = true;
        Assert.True(options.SyncAdminRole(user));
        Assert.True(user.IsAdmin);
        Assert.False(options.SyncAdminRole(user));
    }

    [Fact]
    public void SyncAdminRole_revokes_the_role_when_the_email_leaves_the_list()
    {
        AdminOptions options = new() { Emails = "autre@collector.shop" };
        User user = new() { Email = "ancien-admin@collector.shop", DisplayName = "Ex", PasswordHash = "x", IsEmailConfirmed = true, IsAdmin = true };

        Assert.True(options.SyncAdminRole(user));
        Assert.False(user.IsAdmin);
    }
}
