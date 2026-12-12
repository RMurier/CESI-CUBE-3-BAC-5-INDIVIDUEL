using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit.Sdk;

namespace Collector.Acceptance.Tests;

public enum AcceptanceService
{
    Identity,
    Catalog,
    Moderation,
    Notification,
}

/// <summary>Compte réel créé via Identity (inscription puis connexion) : aucun jeton fabriqué.</summary>
public sealed record TestAccount(Guid UserId, string Email, string AccessToken);

internal sealed record RegisterResponse(Guid Id, string Email, string DisplayName);
internal sealed record LoginResponse(string AccessToken, string RefreshToken, List<string> Roles);
internal sealed record CreatedResource(Guid Id);
internal sealed record RabbitQueue(string Name, int Consumers);

/// <summary>
/// Accès aux services démarrés par <c>docker-compose.acceptance.yml</c> : URLs (variables
/// <c>ACCEPTANCE_&lt;SERVICE&gt;_URL</c>, défauts = ports publiés par le compose), clients HTTP, attente
/// du démarrage et attentes asynchrones bornées (<see cref="WaitUntilAsync{T}"/>).
/// </summary>
public sealed class AcceptanceEnvironment : IDisposable
{
    public static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Files dont la liaison doit précéder le premier test : un événement publié avant que la file de
    /// son consumer existe est perdu (exchange topic sans file liée).
    /// </summary>
    private static readonly string[] RequiredQueues =
    [
        "moderation.article-submitted",
        "catalog.article-moderation-result",
        "notification.article-published",
        "notification.email-confirmation-requested",
    ];

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly SocketsHttpHandler _handler = new() { PooledConnectionLifetime = TimeSpan.FromMinutes(1) };
    private readonly Dictionary<AcceptanceService, Uri> _baseUrls = new()
    {
        [AcceptanceService.Identity] = UrlFromEnvironment("ACCEPTANCE_IDENTITY_URL", "http://localhost:5101"),
        [AcceptanceService.Catalog] = UrlFromEnvironment("ACCEPTANCE_CATALOG_URL", "http://localhost:5102"),
        [AcceptanceService.Moderation] = UrlFromEnvironment("ACCEPTANCE_MODERATION_URL", "http://localhost:5103"),
        [AcceptanceService.Notification] = UrlFromEnvironment("ACCEPTANCE_NOTIFICATION_URL", "http://localhost:5104"),
    };

    private readonly Uri _rabbitMqManagementUrl = UrlFromEnvironment("ACCEPTANCE_RABBITMQ_URL", "http://localhost:15672");
    private readonly string _rabbitMqUser = Environment.GetEnvironmentVariable("ACCEPTANCE_RABBITMQ_USER") ?? "collector";
    private readonly string _rabbitMqPassword = Environment.GetEnvironmentVariable("ACCEPTANCE_RABBITMQ_PASSWORD") ?? "acceptance_only";

    /// <summary>Chemin du compose (pour <c>docker compose logs</c>) : variable ou recherche depuis le dossier de sortie.</summary>
    public string ComposeFile { get; } = Environment.GetEnvironmentVariable("ACCEPTANCE_COMPOSE_FILE") ?? FindComposeFile();

    /// <summary>Suffixe aléatoire pour des données uniques par exécution (emails, mots-clés, titres).</summary>
    public static string NewRunId() => Guid.NewGuid().ToString("N")[..8];

    public HttpClient Client(AcceptanceService service, string? accessToken = null)
    {
        HttpClient client = new(_handler, disposeHandler: false)
        {
            BaseAddress = _baseUrls[service],
            Timeout = TimeSpan.FromSeconds(10),
        };
        if (accessToken is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }
        return client;
    }

    /// <summary>Attend <c>/health/ready</c> des 4 services puis la liaison des files RabbitMQ.</summary>
    public async Task WaitForReadinessAsync()
    {
        foreach (AcceptanceService service in _baseUrls.Keys)
        {
            using HttpClient client = Client(service);
            await WaitUntilAsync($"démarrage de {service}", async () =>
            {
                using HttpResponseMessage response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));
                return response.IsSuccessStatusCode;
            });
        }

        using HttpClient rabbit = new(_handler, disposeHandler: false)
        {
            BaseAddress = _rabbitMqManagementUrl,
            Timeout = TimeSpan.FromSeconds(10),
        };
        rabbit.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_rabbitMqUser}:{_rabbitMqPassword}")));

        await WaitUntilAsync("liaison des files RabbitMQ", async () =>
        {
            List<RabbitQueue> queues = await rabbit.GetFromJsonAsync<List<RabbitQueue>>(new Uri("/api/queues", UriKind.Relative), Json) ?? [];
            // consumers >= 1 : la file est déclarée, liée (QueueBind précède BasicConsume) et consommée.
            return RequiredQueues.All(name => queues.Exists(q => q.Name == name && q.Consumers > 0));
        });
    }

    /// <summary>
    /// Sonde <paramref name="probe"/> toutes les secondes jusqu'à un résultat non nul ; au-delà de
    /// <see cref="StepTimeout"/>, échoue en nommant l'étape manquante (avec la dernière erreur observée).
    /// </summary>
    public static async Task<T> WaitUntilAsync<T>(string step, Func<Task<T?>> probe)
        where T : class
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        string? lastError = null;

        for (TimeSpan remaining = StepTimeout; remaining > TimeSpan.Zero; remaining = StepTimeout - elapsed.Elapsed)
        {
            try
            {
                T? result = await probe().WaitAsync(remaining);
                if (result is not null) return result;
            }
            catch (TimeoutException)
            {
                break;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                // Service pas encore joignable, requête trop lente ou réponse non JSON : on réessaie.
                lastError = $"{ex.GetType().Name} : {ex.Message}";
            }

            TimeSpan left = StepTimeout - elapsed.Elapsed;
            if (left <= TimeSpan.Zero) break;
            await Task.Delay(left < PollInterval ? left : PollInterval);
        }

        string detail = lastError is null ? string.Empty : $" (dernière erreur : {lastError})";
        throw new XunitException($"Étape « {step} » non observée en {StepTimeout.TotalSeconds:0} s{detail}.");
    }

    public static async Task WaitUntilAsync(string step, Func<Task<bool>> condition) =>
        await WaitUntilAsync<object>(step, async () => await condition() ? new object() : null);

    /// <summary>Inscription puis connexion d'un compte réel ; <paramref name="becomeSeller"/> ajoute le rôle vendeur.</summary>
    public async Task<TestAccount> CreateAccountAsync(string emailPrefix, bool becomeSeller = false)
    {
        string email = $"{emailPrefix}@collector.test";
        const string password = "Acceptance_Only!1";

        using HttpClient identity = Client(AcceptanceService.Identity);
        using HttpResponseMessage registered = await identity.PostAsJsonAsync(
            new Uri("/auth/register", UriKind.Relative), new { email, password, displayName = emailPrefix }, Json);
        await EnsureSuccessAsync(registered, $"inscription de {email}");
        RegisterResponse user = (await registered.Content.ReadFromJsonAsync<RegisterResponse>(Json))!;

        string token = await LoginAsync(email, password);
        if (becomeSeller)
        {
            using HttpClient authenticated = Client(AcceptanceService.Identity, token);
            using HttpResponseMessage seller = await authenticated.PostAsync(new Uri("/auth/become-seller", UriKind.Relative), content: null);
            await EnsureSuccessAsync(seller, $"passage vendeur de {email}");
            // Le rôle Seller n'est porté que par un jeton émis après le changement.
            token = await LoginAsync(email, password);
        }

        return new TestAccount(user.Id, email, token);
    }

    public async Task<string> LoginAsync(string email, string password) =>
        (await LoginWithRolesAsync(email, password)).AccessToken;

    internal async Task<LoginResponse> LoginWithRolesAsync(string email, string password)
    {
        using HttpClient identity = Client(AcceptanceService.Identity);
        using HttpResponseMessage response = await identity.PostAsJsonAsync(
            new Uri("/auth/login", UriKind.Relative), new { email, password }, Json);
        await EnsureSuccessAsync(response, $"connexion de {email}");
        return (await response.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
    }

    /// <summary>Échoue avec le statut et le corps de la réponse (plus parlant qu'EnsureSuccessStatusCode).</summary>
    public static async Task EnsureSuccessAsync(HttpResponseMessage response, string action)
    {
        if (response.IsSuccessStatusCode) return;
        string body = await response.Content.ReadAsStringAsync();
        throw new XunitException($"Échec de « {action} » : HTTP {(int)response.StatusCode} {body}");
    }

    /// <summary>Sortie de <c>docker compose logs</c> d'un service du compose d'acceptation.</summary>
    public async Task<string> ReadComposeLogsAsync(string service)
    {
        ProcessStartInfo startInfo = new("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (string argument in new[] { "compose", "-f", ComposeFile, "logs", "--no-color", "--no-log-prefix", service })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Impossible de lancer « docker compose logs ».");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"« docker compose -f {ComposeFile} logs {service} » a échoué (code {process.ExitCode}) : {await stderr}");
        }
        return await stdout;
    }

    public void Dispose() => _handler.Dispose();

    private static Uri UrlFromEnvironment(string variable, string fallback) =>
        new(Environment.GetEnvironmentVariable(variable) ?? fallback);

    private static string FindComposeFile()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "docker-compose.acceptance.yml");
            if (File.Exists(candidate)) return candidate;
        }
        throw new InvalidOperationException(
            "docker-compose.acceptance.yml introuvable depuis le dossier de sortie : définir ACCEPTANCE_COMPOSE_FILE.");
    }
}
