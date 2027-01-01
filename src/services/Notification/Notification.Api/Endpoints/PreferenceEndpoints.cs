using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Endpoints;

public sealed record TopicPreference(bool OnSite, string Email);
public sealed record PreferencesView(TopicPreference? Interests, TopicPreference? Offers)
{
    public static PreferencesView From(NotificationPreference p) => new(
        new TopicPreference(p.InterestsOnSite, p.InterestsEmail.ToString()), new TopicPreference(p.OffersOnSite, p.OffersEmail.ToString()));
}

/// <summary>Chacun choisit comment il est prévenu, par sujet.</summary>
public static class PreferenceEndpoints
{
    public static void MapPreferenceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/preferences", async (ClaimsPrincipal principal, NotificationDbContext db, CancellationToken cancellationToken) =>
        {
            Guid userId = UserId(principal);
            return PreferencesView.From(
                await db.Preferences.FindAsync([userId], cancellationToken) ?? new NotificationPreference { UserId = userId });
        }).RequireAuthorization();
        app.MapPut("/preferences", Save).RequireAuthorization();
    }

    private static async Task<IResult> Save(PreferencesView request, ClaimsPrincipal principal, NotificationDbContext db, CancellationToken cancellationToken)
    {
        if (request is not { Interests: { } interests, Offers: { } offers }
            || Parse(interests.Email) is not { } interestsEmail || Parse(offers.Email) is not { } offersEmail)
        {
            return Results.BadRequest(new { message = "Choix de notification inconnu." });
        }

        Guid userId = UserId(principal);
        NotificationPreference? preference = await db.Preferences.FindAsync([userId], cancellationToken);
        if (preference is null)
        {
            preference = new NotificationPreference { UserId = userId };
            db.Preferences.Add(preference);
        }
        preference.InterestsOnSite = interests.OnSite;
        preference.InterestsEmail = interestsEmail;
        preference.OffersOnSite = offers.OnSite;
        preference.OffersEmail = offersEmail;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Results.Conflict(new { message = "Vos choix viennent d'être enregistrés ailleurs. Rechargez la page." });
        }

        // Plus d'email voulu sur un sujet : ce qui attendait le prochain résumé ne part pas non plus.
        List<NotificationTopic> silenced = Enum.GetValues<NotificationTopic>().Where(t => preference.Email(t) == EmailFrequency.Never).ToList();
        await db.PendingDigestItems.Where(i => i.UserId == userId && silenced.Contains(i.Topic)).ExecuteDeleteAsync(cancellationToken);
        return Results.Ok(PreferencesView.From(preference));
    }

    private static EmailFrequency? Parse(string? value) =>
        Enum.GetValues<EmailFrequency>().Cast<EmailFrequency?>().FirstOrDefault(f => f.ToString() == value);

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
