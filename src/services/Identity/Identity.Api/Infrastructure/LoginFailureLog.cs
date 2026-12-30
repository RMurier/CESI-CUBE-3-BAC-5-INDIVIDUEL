using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Identity.Api.Infrastructure;

/// <summary>
/// Journalise les connexions refusées en Warning : le pont <c>AddOmniaLogging</c> les transmet à Omnia
/// (niveau minimal et plafond par minute déjà appliqués). Jamais d'email ni de mot de passe en clair dans
/// le message : seul un identifiant d'email haché (HMAC) permet de corréler les tentatives.
/// </summary>
public static partial class LoginFailureLog
{
    /// <summary>Catégorie de logger dédiée (le pont Omnia préfixe déjà par le nom du service).</summary>
    public const string Category = "Identity.LoginFailures";

    public const string InvalidCredentialsCause = "identifiants invalides";
    public const string SuspendedCause = "compte suspendu";
    public const string RateLimitedCause = "limite atteinte";

    /// <summary>
    /// HMAC-SHA256 de l'email normalisé (sans espaces autour, en minuscules), clé <c>Jwt:SigningKey</c> :
    /// un SHA-256 nu se retrouverait par dictionnaire. 16 premiers caractères hexadécimaux minuscules.
    /// </summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Normalisation d'email pour un hash, pas une comparaison : les minuscules sont la forme canonique attendue.")]
    public static string EmailHash(string email, string key)
    {
        string normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
        byte[] mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexStringLower(mac)[..16];
    }

    public static void InvalidCredentials(ILogger logger, string emailHash) => LoginRefused(logger, InvalidCredentialsCause, emailHash);

    public static void Suspended(ILogger logger, string emailHash) => LoginRefused(logger, SuspendedCause, emailHash);

    public static void RateLimited(ILogger logger, string emailHash) => LoginRefused(logger, RateLimitedCause, emailHash);

    /// <summary>Limite atteinte sans email exploitable (autre route, ou corps illisible).</summary>
    public static void RateLimitedWithoutEmail(ILogger logger, string route) => RequestRefused(logger, RateLimitedCause, route);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Connexion refusée : {Cause} (email {EmailHash})")]
    private static partial void LoginRefused(ILogger logger, string cause, string emailHash);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Connexion refusée : {Cause} (route {Route})")]
    private static partial void RequestRefused(ILogger logger, string cause, string route);
}
