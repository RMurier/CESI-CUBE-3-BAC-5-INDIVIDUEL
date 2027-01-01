using Microsoft.EntityFrameworkCore;
using Notification.Api.Domain;

namespace Notification.Api.Infrastructure;

/// <param name="Remaining">Personnes encore à traiter : l'appelant recommence tant qu'il en reste.</param>
public sealed record DigestResult(int Sent, int Failed, int Remaining);

/// <summary>Envoie le résumé quotidien. Appelé par Airflow, par petits lots pour tenir dans le délai d'une requête.</summary>
public sealed class DigestSender(NotificationDbContext db, IEmailSender emailSender, IConfiguration configuration)
{
    public const int UsersPerCall = 5;
    private const int MaxItems = 30;
    // Plus long qu'une requête, plus court que le délai avant un nouvel essai d'Airflow (5 min).
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromDays(7);

    public async Task<DigestResult> SendAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset expired = now - GiveUpAfter;
        DateTimeOffset retryBefore = now - RetryAfter;
        await db.PendingDigestItems.Where(i => i.CreatedAt < expired).ExecuteDeleteAsync(cancellationToken);

        IQueryable<PendingDigestItem> due = db.PendingDigestItems.Where(i => i.AttemptedAt == null || i.AttemptedAt < retryBefore);
        List<Guid> userIds = await due.Select(i => i.UserId).Distinct().OrderBy(id => id).Take(UsersPerCall).ToListAsync(cancellationToken);
        int sent = 0;
        int failed = 0;
        foreach (Guid userId in userIds)
        {
            // Réservé avant l'envoi : deux appels simultanés n'envoient pas deux résumés.
            await due.Where(i => i.UserId == userId).ExecuteUpdateAsync(i => i.SetProperty(x => x.AttemptedAt, now), cancellationToken);
            IQueryable<PendingDigestItem> claimed = db.PendingDigestItems.Where(i => i.UserId == userId && i.AttemptedAt == now);
            List<PendingDigestItem> items = await claimed.AsNoTracking().OrderByDescending(i => i.CreatedAt).ToListAsync(cancellationToken);
            if (items.Count == 0) continue;

            if (await emailSender.SendAsync(userId, Build(items), cancellationToken))
            {
                await claimed.ExecuteDeleteAsync(CancellationToken.None);
                sent++;
            }
            else
            {
                failed++;
            }
        }

        return new DigestResult(sent, failed, await due.Select(i => i.UserId).Distinct().CountAsync(cancellationToken));
    }

    private EmailContent Build(List<PendingDigestItem> items)
    {
        string count = items.Count == 1 ? "1 nouveauté" : $"{items.Count} nouveautés";
        string more = items.Count > MaxItems ? $" Voici les {MaxItems} plus récentes." : "";
        return new EmailContent(
            $"Votre résumé du jour : {count}", "Votre résumé du jour", $"{count} depuis le dernier résumé.{more}",
            "Voir mes notifications", configuration.SiteUrl("/notifications"))
        {
            Items = items.Take(MaxItems).Select(i => (i.Message, configuration.SiteUrl(i.Link))).ToList(),
            Note = "Pour changer la fréquence de ces emails, ouvrez la page Notifications.",
        };
    }
}
