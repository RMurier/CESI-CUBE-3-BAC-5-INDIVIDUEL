using System.Security.Cryptography;
using System.Text;
using Collector.Contracts.Events;
using Collector.Messaging;
using Identity.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Identity.Api.Infrastructure;

/// <summary>Mot de passe oublié (lien par email) et changement de mot de passe.</summary>
public sealed class PasswordService(IdentityDbContext db, IEventBus eventBus)
{
    public const int MinLength = 8;
    public const string TooShort = "Le mot de passe doit faire au moins 8 caractères.";

    /// <summary>Durée de vie du lien. La date limite est enregistrée en base et relue à l'utilisation.</summary>
    public static readonly TimeSpan Expiry = TimeSpan.FromMinutes(15);

    /// <summary>Un seul email par minute et par compte : on ne peut pas inonder la boîte de quelqu'un.</summary>
    private static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(1);

    public static bool IsAcceptable(string? password) => password is { Length: >= MinLength };

    /// <summary>Envoie un lien si le compte existe. Ne dit jamais à l'appelant si c'est le cas.</summary>
    public async Task RequestResetAsync(string email, CancellationToken cancellationToken)
    {
        User? user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user is null || user.IsSuspended) return;

        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset recent = now - MinInterval;
        if (await db.PasswordResetTokens.AnyAsync(t => t.UserId == user.Id && t.CreatedAt > recent, cancellationToken)) return;

        string raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        PasswordResetToken token = new() { UserId = user.Id, TokenHash = Hash(raw), ExpiresAt = now + Expiry };
        // L'email est demandé avant la validation : si l'envoi échoue, rien n'est gardé et la personne peut réessayer.
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Seul le dernier lien envoyé fonctionne.
        await db.PasswordResetTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
        db.PasswordResetTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(new PasswordResetRequestedEvent(user.Id, raw, token.ExpiresAt), CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
    }

    /// <summary>Faux si le lien est inconnu, déjà utilisé ou trop vieux.</summary>
    public async Task<bool> ResetAsync(string raw, string newPassword, CancellationToken cancellationToken)
    {
        string hash = Hash(raw);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        PasswordResetToken? token = await db.PasswordResetTokens.AsNoTracking()
            .SingleOrDefaultAsync(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now, cancellationToken);
        if (token is null) return false;

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Mise à jour conditionnelle : deux requêtes simultanées ne peuvent pas utiliser le même lien.
        int used = await db.PasswordResetTokens.Where(t => t.Id == token.Id && t.UsedAt == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.UsedAt, now), cancellationToken);
        User? user = await db.Users.FindAsync([token.UserId], cancellationToken);
        if (used == 0 || user is null) return false;

        await SetAsync(user, newPassword);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>Changement depuis le compte, une fois le mot de passe actuel vérifié.</summary>
    public async Task ChangeAsync(User user, string newPassword)
    {
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync();
        await SetAsync(user, newPassword);
        await transaction.CommitAsync();
    }

    /// <summary>
    /// Change le mot de passe, ferme toutes les sessions et annule les liens en attente. Les jetons de session sont
    /// supprimés et non révoqués : un jeton révoqué rejoué par un ancien appareil fermerait aussi la nouvelle session.
    /// </summary>
    private async Task SetAsync(User user, string newPassword)
    {
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await db.SaveChangesAsync();
        await db.RefreshTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync();
        await db.PasswordResetTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync();
    }

    private static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
}
