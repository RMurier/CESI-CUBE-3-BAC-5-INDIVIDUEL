using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Sdk;

namespace Collector.Acceptance.Tests;

/// <summary>
/// Fixture de classe : attend que l'environnement soit prêt, puis crée la catégorie des articles avec un
/// vrai compte Admin (<c>POST /categories</c> est réservé à ce rôle). L'email du compte est désigné par
/// <c>Admin__Emails</c> dans le compose ; le rôle n'est accordé qu'à un email confirmé, donc le lien de
/// confirmation est lu dans les logs de Notification (stub <c>LoggingEmailSender</c>) puis ouvert.
/// Aucune insertion SQL, aucun endpoint de test.
/// </summary>
public sealed partial class AdminBootstrap : IAsyncLifetime
{
    private const string AdminPassword = "Acceptance_Only!1";

    private readonly string _adminEmail =
        Environment.GetEnvironmentVariable("ACCEPTANCE_ADMIN_EMAIL") ?? "admin.acceptance@collector.test";

    public AcceptanceEnvironment Env { get; } = new();

    public Guid CategoryId { get; private set; }

    public async Task InitializeAsync()
    {
        await Env.WaitForReadinessAsync();
        string adminToken = await ObtainAdminTokenAsync();

        using HttpClient catalog = Env.Client(AcceptanceService.Catalog, adminToken);
        using HttpResponseMessage created = await catalog.PostAsJsonAsync(
            new Uri("/categories", UriKind.Relative), new { name = $"Figurines-{AcceptanceEnvironment.NewRunId()}" }, AcceptanceEnvironment.Json);
        await AcceptanceEnvironment.EnsureSuccessAsync(created, "création de la catégorie par l'admin");
        CategoryId = (await created.Content.ReadFromJsonAsync<CreatedResource>(AcceptanceEnvironment.Json))!.Id;
    }

    public Task DisposeAsync()
    {
        Env.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> ObtainAdminTokenAsync()
    {
        using HttpClient identity = Env.Client(AcceptanceService.Identity);
        using HttpResponseMessage registered = await identity.PostAsJsonAsync(
            new Uri("/auth/register", UriKind.Relative),
            new { email = _adminEmail, password = AdminPassword, displayName = "Admin acceptation" },
            AcceptanceEnvironment.Json);

        if (registered.StatusCode == HttpStatusCode.Conflict)
        {
            // Compose réutilisé sans "down -v" : le compte existe déjà, confirmé lors d'une exécution précédente.
            LoginResponse existing = await Env.LoginWithRolesAsync(_adminEmail, AdminPassword);
            if (existing.Roles.Contains("Admin")) return existing.AccessToken;
            throw new XunitException(
                $"Le compte {_adminEmail} existe déjà sans rôle Admin (email jamais confirmé) : relancer l'environnement " +
                "avec « docker compose -f docker-compose.acceptance.yml down -v » puis « up -d --build --wait ».");
        }

        await AcceptanceEnvironment.EnsureSuccessAsync(registered, "inscription du compte admin");
        Guid adminId = (await registered.Content.ReadFromJsonAsync<RegisterResponse>(AcceptanceEnvironment.Json))!.Id;

        string confirmationToken = await AcceptanceEnvironment.WaitUntilAsync("confirmation email", async () =>
            FindConfirmationToken(await Env.ReadComposeLogsAsync("notification"), adminId));

        using HttpResponseMessage confirmed = await identity.GetAsync(
            new Uri($"/auth/confirm-email?token={confirmationToken}", UriKind.Relative));
        await AcceptanceEnvironment.EnsureSuccessAsync(confirmed, "ouverture du lien de confirmation");

        // Le rôle Admin est recalculé à la connexion, une fois l'email confirmé.
        LoginResponse login = await Env.LoginWithRolesAsync(_adminEmail, AdminPassword);
        Assert.Contains("Admin", login.Roles);
        return login.AccessToken;
    }

    /// <summary>
    /// Jeton (déjà encodé pour l'URL) du lien envoyé à <paramref name="userId"/>, cherché après la ligne
    /// <c>[EMAIL STUB] À user {userId}</c> ; null tant que l'email n'a pas été journalisé.
    /// </summary>
    private static string? FindConfirmationToken(string logs, Guid userId)
    {
        int marker = logs.IndexOf($"[EMAIL STUB] À user {userId}", StringComparison.Ordinal);
        // Repli si le format de log échappe les caractères non ASCII (formateur JSON) : l'id seul suffit,
        // le compte admin ne reçoit aucun autre email.
        if (marker < 0) marker = logs.IndexOf(userId.ToString(), StringComparison.Ordinal);
        if (marker < 0) return null;

        Match link = ConfirmationLink().Match(logs, marker);
        return link.Success ? link.Groups["token"].Value : null;
    }

    // Caractères produits par Uri.EscapeDataString : le jeton s'arrête au premier autre caractère.
    [GeneratedRegex(@"/auth/confirm-email\?token=(?<token>[A-Za-z0-9\-._~%]+)")]
    private static partial Regex ConfirmationLink();
}
