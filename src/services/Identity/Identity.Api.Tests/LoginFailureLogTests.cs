using Identity.Api.Infrastructure;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Unit")]
public sealed class LoginFailureLogTests
{
    private const string Key = "unit-test-signing-key-min-32-characters!";

    [Fact]
    public void Same_email_gives_the_same_hash_whatever_the_case_or_surrounding_spaces()
    {
        string first = LoginFailureLog.EmailHash("Bob@X.fr", Key);
        string second = LoginFailureLog.EmailHash("  bob@x.fr  ", Key);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Different_emails_give_different_hashes()
    {
        Assert.NotEqual(LoginFailureLog.EmailHash("bob@x.fr", Key), LoginFailureLog.EmailHash("alice@x.fr", Key));
    }

    [Fact]
    public void Hash_is_16_lowercase_hex_characters_and_does_not_contain_the_email()
    {
        string hash = LoginFailureLog.EmailHash("bob@x.fr", Key);

        Assert.Matches("^[0-9a-f]{16}$", hash);
        Assert.DoesNotContain("bob", hash, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Hash_depends_on_the_key()
    {
        Assert.NotEqual(LoginFailureLog.EmailHash("bob@x.fr", Key), LoginFailureLog.EmailHash("bob@x.fr", Key + "-other"));
    }
}
