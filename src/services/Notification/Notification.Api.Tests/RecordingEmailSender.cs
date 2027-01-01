using Notification.Api.Infrastructure;

namespace Notification.Api.Tests;

/// <summary>Garde les emails au lieu de les envoyer. <see cref="Failing"/> simule une panne du serveur d'envoi.</summary>
internal sealed class RecordingEmailSender : IEmailSender
{
    public List<EmailContent> Sent { get; } = [];
    public List<Guid> Recipients { get; } = [];
    public bool Failing { get; set; }

    public Task<bool> SendAsync(Guid userId, EmailContent content, CancellationToken cancellationToken = default)
    {
        if (Failing) return Task.FromResult(false);
        Sent.Add(content);
        Recipients.Add(userId);
        return Task.FromResult(true);
    }
}
