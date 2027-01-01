using Microsoft.Extensions.Options;
using Prometheus;
using Identity.Api.Contracts;
using System.Security.Claims;
using System.Text;
using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Collector.Observability;
using Collector.Messaging;
using Collector.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("omnia");
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IOmniaClient>(sp =>
    new OmniaClient(sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>(), "Identity"));
// Logs ILogger >= Warning transférés à Omnia (file bornée, plafond par minute).
builder.AddOmniaLogging();

// Endpoint /metrics sur un port dédié (jamais exposé par Traefik, scrapé par Prometheus via l'IP du pod).
// Désactivé si Metrics:Port est absent (tests d'intégration : plusieurs hôtes dans le même processus).
var metricsPort = builder.Configuration.GetValue<int?>("Metrics:Port");
if (metricsPort is not null)
{
    builder.Services.AddMetricServer(options => options.Port = (ushort)metricsPort.Value);
}

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<AdminOptions>(builder.Configuration.GetSection(AdminOptions.SectionName));
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<RefreshTokenService>();
builder.Services.AddScoped<EmailConfirmationService>();
builder.Services.AddScoped<PasswordService>();
builder.Services.AddCollectorEventBus(builder.Configuration);
builder.Services.AddHttpClient<ICatalogAccountClient, CatalogAccountClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Catalog:InternalBaseUrl"]
        ?? throw new InvalidOperationException("Configuration 'Catalog:InternalBaseUrl' manquante."));
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException("Configuration 'Jwt' manquante.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Sans ça, JwtSecurityTokenHandler remappe "sub" vers l'URI long historique
        // (ClaimTypes.NameIdentifier) à la lecture du token : FindFirstValue(JwtRegisteredClaimNames.Sub)
        // renvoie alors toujours null, et Guid.Parse(null) lève une ArgumentNullException (500) sur
        // tout endpoint qui lit l'identité de l'appelant (ex: /auth/become-seller).
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
        };
    });
builder.Services.AddAuthorization();

var frontendOrigin = builder.Configuration["Cors:FrontendOrigin"]
    ?? throw new InvalidOperationException("Configuration 'Cors:FrontendOrigin' manquante.");
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(frontendOrigin)
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Derrière Traefik, l'IP du client arrive dans X-Forwarded-For : sans ça le rate limiter verrait
// une seule IP (celle du proxy) et bloquerait tout le monde d'un coup.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Anti brute-force / credential stuffing : fenêtre fixe par IP sur les endpoints d'authentification.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Trace chaque rejet dans Omnia (via ILogger, cf. LoginFailureLog) pour repérer une rafale de
    // force brute ; le code 429 est déjà posé avant cet appel.
    options.OnRejected = async (context, cancellationToken) =>
    {
        HttpContext httpContext = context.HttpContext;
        ILogger logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LoginFailureLog.Category);
        string route = httpContext.Request.Path.Value ?? string.Empty;
        string? email = null;
        // Corps lu seulement s'il est petit et de taille annoncée : un rejet ne doit pas coûter la lecture
        // d'un corps arbitrairement gros envoyé par l'attaquant.
        long? contentLength = httpContext.Request.ContentLength;
        if (string.Equals(route.TrimEnd('/'), "/auth/login", StringComparison.OrdinalIgnoreCase)
            && contentLength is > 0 and <= 4096)
        {
            try
            {
                LoginRequest? attempted = await httpContext.Request.ReadFromJsonAsync<LoginRequest>(cancellationToken);
                email = attempted?.Email;
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or BadHttpRequestException or InvalidOperationException or IOException or OperationCanceledException)
            {
                // Corps illisible : on journalise quand même, sans hash.
            }
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            LoginFailureLog.RateLimitedWithoutEmail(logger, route);
        }
        else
        {
            LoginFailureLog.RateLimited(logger, LoginFailureLog.EmailHash(email, jwtOptions.SigningKey));
        }
    };
    // Config lue à la requête (et non au démarrage) pour pouvoir être surchargée par les tests.
    options.AddPolicy("auth", httpContext =>
    {
        var config = httpContext.RequestServices.GetRequiredService<IConfiguration>();
        return RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = config.GetValue("RateLimiting:AuthPermitLimit", 10),
                Window = TimeSpan.FromSeconds(config.GetValue("RateLimiting:AuthWindowSeconds", 60)),
                QueueLimit = 0,
            });
    });
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<IdentityDbContext>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    // Prototype : EnsureCreated plutôt que des migrations formelles (cf. README section 11).
    var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    await db.EnsureCreatedAndUpToDateAsync();
}

app.UseCorrelationId();
app.UseOmniaExceptionLogging(app.Environment.IsDevelopment());

app.UseHttpMetrics();
app.UseForwardedHeaders();
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready");

app.MapPost("/auth/register", async (RegisterRequest request, IdentityDbContext db, EmailConfirmationService confirmations, IEventBus eventBus) =>
{
    if (await db.Users.AnyAsync(u => u.Email == request.Email))
    {
        return Results.Conflict(new { message = "Un compte existe déjà avec cet email." });
    }

    var user = new User
    {
        Email = request.Email,
        DisplayName = request.DisplayName,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
    };

    db.Users.Add(user);
    await db.SaveChangesAsync();

    (string confirmationToken, DateTimeOffset expiresAt) = await confirmations.IssueAsync(user);
    await eventBus.PublishAsync(new EmailConfirmationRequestedEvent(user.Id, user.Email, confirmationToken, expiresAt));

    return Results.Created($"/users/{user.Id}", new { user.Id, user.Email, user.DisplayName });
}).RequireRateLimiting("auth");

// Lien cliqué depuis l'email de confirmation (voir EmailConfirmationRequestedConsumer, Notification.Api) :
// doit rester un GET simple (pas d'appel JS), donc réponse HTML directe plutôt qu'un redirect vers le frontend.
app.MapGet("/auth/confirm-email", async (string? token, EmailConfirmationService confirmations) =>
{
    // Lien tronqué par un client mail : même page qu'un jeton inconnu, pas le 400 nu du framework.
    bool confirmed = !string.IsNullOrEmpty(token) && await confirmations.ConfirmAsync(token);
    return confirmed ? EmailConfirmationPage.Confirmed(frontendOrigin) : EmailConfirmationPage.Invalid(frontendOrigin);
}).AllowAnonymous();

app.MapPost("/auth/login", async (LoginRequest request, IdentityDbContext db, JwtTokenService tokenService, RefreshTokenService refreshTokens, IOmniaClient omnia, IOptions<AdminOptions> admins, ILoggerFactory loggerFactory) =>
{
    var user = await db.Users.SingleOrDefaultAsync(u => u.Email == request.Email);
    if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
    {
        LoginFailureLog.InvalidCredentials(loggerFactory.CreateLogger(LoginFailureLog.Category), LoginFailureLog.EmailHash(request.Email, jwtOptions.SigningKey));
        return Results.Unauthorized();
    }
    if (user.IsSuspended)
    {
        LoginFailureLog.Suspended(loggerFactory.CreateLogger(LoginFailureLog.Category), LoginFailureLog.EmailHash(request.Email, jwtOptions.SigningKey));
        return SuspendedAccount.Response();
    }
    if (admins.Value.SyncAdminRole(user)) await db.SaveChangesAsync();

    var token = tokenService.IssueToken(user);
    var refreshToken = await refreshTokens.IssueAsync(user);
    await omnia.TrackLoginAsync(user.Id.ToString());
    return Results.Ok(new { accessToken = token, refreshToken, roles = user.Roles() });
}).RequireRateLimiting("auth");

app.MapPost("/auth/refresh", async (RefreshRequest request, IdentityDbContext db, JwtTokenService tokenService, RefreshTokenService refreshTokens, IOptions<AdminOptions> admins, CancellationToken cancellationToken) =>
{
    if (await refreshTokens.BelongsToSuspendedAccountAsync(request.RefreshToken, cancellationToken)) return SuspendedAccount.Response();
    User? user = await refreshTokens.ConsumeAsync(request.RefreshToken);
    if (user is null) return Results.Unauthorized();
    if (admins.Value.SyncAdminRole(user)) await db.SaveChangesAsync(cancellationToken);

    var token = tokenService.IssueToken(user);
    var refreshToken = await refreshTokens.IssueAsync(user);
    return Results.Ok(new { accessToken = token, refreshToken, roles = user.Roles() });
}).RequireRateLimiting("auth");

// Interrogé par le site pendant une session ouverte : c'est ce qui déconnecte un compte suspendu.
// Par jeton de rafraîchissement et non par JWT, qui expire au bout de 15 min sans activité.
app.MapPost("/auth/session", async (RefreshRequest request, RefreshTokenService refreshTokens, CancellationToken cancellationToken) =>
    await refreshTokens.BelongsToSuspendedAccountAsync(request.RefreshToken, cancellationToken)
        ? SuspendedAccount.Response()
        : Results.NoContent());

app.MapPost("/auth/logout", async (RefreshRequest request, RefreshTokenService refreshTokens) =>
{
    await refreshTokens.RevokeAsync(request.RefreshToken);
    return Results.NoContent();
});

app.MapPost("/auth/become-seller", async (ClaimsPrincipal principal, IdentityDbContext db) =>
{
    var userId = Guid.Parse(principal.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)!);
    var user = await db.Users.FindAsync(userId);
    if (user is null) return Results.NotFound();

    user.IsSeller = true;
    await db.SaveChangesAsync();
    return Results.Ok(new { user.Id, roles = user.Roles() });
}).RequireAuthorization();

// Pas de gateway dédié parmi les 5 services : le frontend remonte ses erreurs ici (Identity est
// le service que toute session, connectée ou pas, touche déjà pour l'auth).
app.MapPost("/logs/client-error", async (ClientErrorRequest request, IOmniaClient omnia) =>
{
    await omnia.SendLogAsync(
        category: "FrontendError",
        level: "error",
        message: request.Message,
        // category est préfixée par le nom du service qui relaie l'appel ("Identity.FrontendError"),
        // pas par l'origine réelle de l'erreur : on la précise explicitement pour ne pas laisser croire
        // que c'est Identity qui a planté alors que c'est le navigateur.
        payload: new { service = "Frontend", source = request.Source, stackTrace = request.StackTrace, url = request.Url });
    return Results.NoContent();
}).AllowAnonymous();

// Déclenche volontairement une exception non gérée, pour valider de bout en bout l'envoi vers Omnia
// (UseExceptionHandler -> IOmniaClient -> dashboard) sans attendre un vrai bug. Conservé en
// permanence (utile en démo) : le nom d'environnement (Development/Staging/Production, cf.
// configmap.yaml) et un jeton aléatoire sont inclus dans le message pour distinguer dans le
// dashboard Omnia les appels faits depuis dev/uat/prod.
app.MapGet("/debug/omnia-test", (IWebHostEnvironment env) =>
{
    var token = Random.Shared.Next(1000, 9999);
    throw new InvalidOperationException($"Test manuel de l'intégration Omnia [{env.EnvironmentName}] #{token}.");
}).AllowAnonymous();

// Cible du contact point webhook de Grafana (voir infra/grafana) : relaie ses alertes vers Omnia,
// qui n'a pas de mécanisme d'ingestion dédié aux alertes infra et exige de toute façon une requête
// signée (HMAC) qu'un simple webhook Grafana ne sait pas produire. Appelé uniquement en DNS interne
// au cluster (http://collector-identity.<namespace>/alerts/grafana) : jamais exposé par Traefik,
// donc pas besoin d'authentification en plus de l'isolation réseau déjà en place (NetworkPolicy).
app.MapPost("/alerts/grafana", async (System.Text.Json.JsonElement payload, IOmniaClient omnia) =>
{
    var title = payload.TryGetProperty("title", out var t) ? t.GetString() : null;
    var status = payload.TryGetProperty("status", out var s) ? s.GetString() : "unknown";

    await omnia.SendLogAsync(
        category: "InfrastructureAlert",
        // "resolved" n'est pas une erreur : juste de l'information (l'alerte s'est résorbée).
        level: status == "resolved" ? "info" : "error",
        message: title ?? "Alerte Grafana",
        payload: new { service = "Grafana", status, raw = payload });
    return Results.NoContent();
}).AllowAnonymous();

app.MapMaintenanceEndpoints();

app.MapAdminEndpoints();

app.MapDataResetEndpoints();

app.MapPersonalDataEndpoints();

app.MapProfileEndpoints();

await app.RunAsync();


/// <summary>Exposé pour les tests d'intégration (WebApplicationFactory).</summary>
public partial class Program;
