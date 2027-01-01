using Microsoft.EntityFrameworkCore;
using Notification.Api.Domain;

namespace Notification.Api.Infrastructure;

/// <param name="Message">Texte affiché sur le site et dans le résumé quotidien.</param>
/// <param name="Link">Chemin de la page concernée, par exemple <c>/articles/1</c>.</param>
/// <param name="Email">Email envoyé tout de suite, si la personne l'a choisi.</param>
public sealed record Notice(Guid UserId, string Message, string Link, EmailContent Email);

/// <summary>Prévient chaque personne selon ses choix : sur le site, par email tout de suite, ou dans le résumé quotidien.</summary>
public sealed class Notifier(NotificationDbContext db, IEmailSender emailSender, IConfiguration configuration)
{
    public async Task NotifyAsync(NotificationTopic topic, IReadOnlyCollection<Notice> notices, CancellationToken cancellationToken)
    {
        List<Guid> userIds = notices.Select(n => n.UserId).Distinct().ToList();
        Dictionary<Guid, NotificationPreference> preferences = await db.Preferences.AsNoTracking()
            .Where(p => userIds.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, cancellationToken);

        List<Notice> immediate = [];
        foreach (Notice notice in notices)
        {
            NotificationPreference preference = preferences.GetValueOrDefault(notice.UserId) ?? new NotificationPreference { UserId = notice.UserId };
            if (preference.OnSite(topic))
            {
                db.Notifications.Add(new UserNotification { UserId = notice.UserId, Message = notice.Message, Link = notice.Link });
            }
            switch (preference.Email(topic))
            {
                case EmailFrequency.Immediate:
                    immediate.Add(notice);
                    break;
                case EmailFrequency.Daily:
                    db.PendingDigestItems.Add(new PendingDigestItem { UserId = notice.UserId, Topic = topic, Message = notice.Message, Link = notice.Link });
                    break;
            }
        }

        // Enregistrer d'abord : si la base refuse, le message est rejoué sans avoir déjà envoyé d'email.
        await db.SaveChangesAsync(cancellationToken);
        foreach (Notice notice in immediate)
        {
            EmailContent email = notice.Email with { Note = $"Vous recevez trop d'emails ? Choisissez un résumé par jour : {configuration.SiteUrl("/notifications")}" };
            await emailSender.SendAsync(notice.UserId, email, cancellationToken);
        }
    }
}
