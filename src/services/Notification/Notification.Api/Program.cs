using Prometheus;
using System.Text;
using Collector.Backup;
using Collector.Messaging;
using Collector.Observability;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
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

if (await app.RestoreDatabaseIfAskedAsync<NotificationDbContext>(args)) return;

app.UseCorrelationId();
app.UseOmniaExceptionLogging(app.Environment.IsDevelopment());

app.UseHttpMetrics();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready");
app.MapDatabaseBackup<NotificationDbContext>();

app.MapNotificationEndpoints();
app.MapPreferenceEndpoints();
app.MapMaintenanceEndpoints();

await app.RunAsync();

public partial class Program;
