using Microsoft.AspNetCore.TestHost;
using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Notification.Api.Infrastructure;
using Notification.Api.Messaging;
using Xunit;

namespace Notification.Api.Tests;

[Trait("Category", "Integration")]
public sealed class EmailConfirmationRequestedConsumerTests(NotificationApiFactory factory) : IClassFixture<NotificationApiFactory>
{
    [Fact]
    public async Task Handling_the_event_does_not_throw_even_without_a_real_SMTP_server()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        EmailConfirmationRequestedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<EmailConfirmationRequestedConsumer>.Instance);
        EmailConfirmationRequestedEvent requested = new(
            Guid.NewGuid(), "buyer@example.com", "opaque-token", DateTimeOffset.UtcNow.AddHours(48));

        await ConsumerTestHelper.HandleAsync(consumer, requested, scope.ServiceProvider);
    }

    [Theory]
    [InlineData(15, 1)]
    [InlineData(-1, 0)]
    public async Task The_password_link_is_sent_while_valid_with_the_token_after_the_hash(int minutes, int expectedEmails)
    {
        RecordingEmailSender emails = new();
        using IServiceScope scope = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IEmailSender>(emails))).Services.CreateScope();
        PasswordResetRequestedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<PasswordResetRequestedConsumer>.Instance);

        await ConsumerTestHelper.HandleAsync(
            consumer, new PasswordResetRequestedEvent(Guid.NewGuid(), "opaque-token", DateTimeOffset.UtcNow.AddMinutes(minutes)), scope.ServiceProvider);

        Assert.Equal(expectedEmails, emails.Sent.Count);
        Assert.All(emails.Sent, e => Assert.EndsWith("/nouveau-mot-de-passe#opaque-token", e.ButtonUrl));
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<EmailContent> Sent { get; } = [];

        public Task SendAsync(Guid userId, EmailContent content, CancellationToken cancellationToken = default)
        {
            Sent.Add(content);
            return Task.CompletedTask;
        }
    }
}
