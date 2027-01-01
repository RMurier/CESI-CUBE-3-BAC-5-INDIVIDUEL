using Prometheus;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Notification.Api.Contracts;
using Collector.Messaging;
using Collector.Observability;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Notification.Api.Domain;
using Notification.Api.Endpoints;
using Notification.Api.Infrastructure;
using Notification.Api.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("omnia");
builder.Services.AddHttpClient("identity-internal", client =>
{
    var baseUrl = builder.Configuration["Identity:InternalBaseUrl"];
    if (!string.IsNullOrWhiteSpace(baseUrl)) client.BaseAddress = new Uri(baseUrl);
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IOmniaClient>(sp =>
    new OmniaClient(sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>(), "Notification"));
// Logs ILogger >= Warning transférés à Omnia (file bornée, plafond par minute).
builder.AddOmniaLogging();

// Endpoint /metrics sur un port dédié (jamais exposé par Traefik, scrapé par Prometheus via l'IP du pod).
// Désactivé si Metrics:Port est absent (tests d'intégration : plusieurs hôtes dans le même processus).
var metricsPort = builder.Configuration.GetValue<int?>("Metrics:Port");
if (metricsPort is not null)
{
    builder.Services.AddMetricServer(options => options.Port = (ushort)metricsPort.Value);
}

builder.Services.AddDbContext<NotificationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddCollectorEventBus(builder.Configuration);
builder.Services.AddHostedService<ArticlePublishedConsumer>();
builder.Services.AddHostedService<OrderPaidConsumer>();
builder.Services.AddHostedService<OrderShippedConsumer>();
builder.Services.AddHostedService<OrderReceivedConsumer>();
builder.Services.AddHostedService<EmailConfirmationRequestedConsumer>();
builder.Services.AddHostedService<PasswordResetRequestedConsumer>();
builder.Services.AddHostedService<PriceChangedConsumer>();
builder.Services.AddHostedService<OfferChangedConsumer>();
builder.Services.AddScoped<Notifier>();
builder.Services.AddScoped<DigestSender>();
builder.Services.AddHostedService<UserDeletedConsumer>();
if (builder.Configuration.GetValue<bool>("DataReset:Enabled")) builder.Services.AddHostedService<DataResetConsumer>();
// Smtp:Host absent (local dev, tests) = stub de log, comme Stripe/Omnia (voir IEmailSender.cs).
if (!string.IsNullOrWhiteSpace(builder.Configuration["Smtp:Host"]))
{
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
}
else
{
    builder.Services.AddSingleton<IEmailSender, LoggingEmailSender>();
}

string jwtSigningKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("Configuration 'Jwt:SigningKey' manquante.");
string jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "collector-identity";
string jwtAudience = builder.Configuration["Jwt:Audience"] ?? "collector-api";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Sans ça, "sub" est remappé vers ClaimTypes.NameIdentifier et FindFirstValue(Sub) renvoie null.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey)),
        };
    });
builder.Services.AddAuthorization();

var frontendOrigin = builder.Configuration["Cors:FrontendOrigin"]
    ?? throw new InvalidOperationException("Configuration 'Cors:FrontendOrigin' manquante.");
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(frontendOrigin)
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddHealthChecks()
    .AddDbContextCheck<NotificationDbContext>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
    await db.EnsureCreatedAndUpToDateAsync();
}

app.UseCorrelationId();
app.UseOmniaExceptionLogging(app.Environment.IsDevelopment());

app.UseHttpMetrics();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready");

// L'utilisateur vient toujours du jeton (revendication "sub"), jamais du corps ni de l'URL.
app.MapPost("/subscriptions", async (CreateSubscriptionRequest request, ClaimsPrincipal principal, NotificationDbContext db) =>
{
    string keyword = request.Keyword?.Trim() ?? "";
    // Un mot vide correspondrait à tous les articles.
    if (keyword.Length is < 2 or > 100) return Results.BadRequest(new { message = "Choisissez un mot de 2 à 100 caractères." });
    InterestSubscription subscription = new InterestSubscription { UserId = CurrentUserId(principal), Keyword = keyword };
    db.Subscriptions.Add(subscription);
    await db.SaveChangesAsync();
    return Results.Created($"/subscriptions/{subscription.Id}", subscription);
}).RequireAuthorization();

app.MapGet("/subscriptions", async (ClaimsPrincipal principal, NotificationDbContext db) =>
{
    Guid userId = CurrentUserId(principal);
    return await db.Subscriptions.AsNoTracking().Where(s => s.UserId == userId).OrderBy(s => s.Keyword).ToListAsync();
}).RequireAuthorization();

app.MapDelete("/subscriptions/{id:guid}", async (Guid id, ClaimsPrincipal principal, NotificationDbContext db) =>
{
    Guid userId = CurrentUserId(principal);
    int deleted = await db.Subscriptions.Where(s => s.Id == id && s.UserId == userId).ExecuteDeleteAsync();
    return deleted == 1 ? Results.NoContent() : Results.NotFound();
}).RequireAuthorization();

// RGPD : copie des données de la personne connectée.
app.MapGet("/me/data", async (ClaimsPrincipal principal, NotificationDbContext db) =>
{
    Guid userId = CurrentUserId(principal);
    return Results.Ok(new
    {
        subscriptions = await db.Subscriptions.Where(s => s.UserId == userId).Select(s => s.Keyword).ToListAsync(),
        notifications = await db.Notifications.Where(n => n.UserId == userId).OrderBy(n => n.CreatedAt)
            .Select(n => new { n.Message, n.Read, n.CreatedAt }).ToListAsync(),
        waitingForDigest = await db.PendingDigestItems.Where(i => i.UserId == userId).OrderBy(i => i.CreatedAt)
            .Select(i => new { i.Message, i.CreatedAt }).ToListAsync(),
        preferences = PreferencesView.From(await db.Preferences.FindAsync(userId) ?? new NotificationPreference { UserId = userId }),
    });
}).RequireAuthorization();

// Route conservée pour le frontend, mais limitée aux notifications de l'appelant.
app.MapGet("/notifications/{userId:guid}", async (Guid userId, ClaimsPrincipal principal, NotificationDbContext db) =>
{
    if (userId != CurrentUserId(principal)) return Results.Forbid();

    List<UserNotification> notifications = await db.Notifications
        .Where(n => n.UserId == userId)
        .OrderByDescending(n => n.CreatedAt)
        .ToListAsync();
    return Results.Ok(notifications);
}).RequireAuthorization();

app.MapPost("/notifications/{id:guid}/read", async (Guid id, ClaimsPrincipal principal, NotificationDbContext db) =>
{
    UserNotification? notification = await db.Notifications.FindAsync(id);
    // 404 (et non 403) pour la notification d'un autre : ne pas révéler son existence.
    if (notification is null || notification.UserId != CurrentUserId(principal)) return Results.NotFound();

    notification.Read = true;
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

app.MapPreferenceEndpoints();
app.MapMaintenanceEndpoints();

await app.RunAsync();

static Guid CurrentUserId(ClaimsPrincipal principal) =>
    Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);


public partial class Program;
