using Prometheus;
using Catalog.Api.Endpoints;
using Catalog.Api.Payments;
using Catalog.Api.Infrastructure;
using Catalog.Api.Messaging;
using Collector.Backup;
using Collector.Messaging;
using Collector.Observability;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("omnia");
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IOmniaClient>(sp =>
    new OmniaClient(sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>(), "Catalog"));
// Logs ILogger >= Warning transférés à Omnia (file bornée, plafond par minute).
builder.AddOmniaLogging();

// Endpoint /metrics sur un port dédié (jamais exposé par Traefik, scrapé par Prometheus via l'IP du pod).
// Désactivé si Metrics:Port est absent (tests d'intégration : plusieurs hôtes dans le même processus).
var metricsPort = builder.Configuration.GetValue<int?>("Metrics:Port");
if (metricsPort is not null)
{
    builder.Services.AddMetricServer(options => options.Port = (ushort)metricsPort.Value);
}

builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddCollectorEventBus(builder.Configuration);

builder.Services.Configure<StripeOptions>(builder.Configuration.GetSection(StripeOptions.SectionName));
if (string.IsNullOrWhiteSpace(builder.Configuration["Stripe:SecretKey"]))
{
    builder.Services.AddSingleton<IPaymentGateway, DisabledPaymentGateway>();
}
else
{
    builder.Services.AddSingleton<IPaymentGateway, StripePaymentGateway>();
}
builder.Services.AddHostedService<ModerationResultConsumer>();
builder.Services.AddHostedService<UserSuspendedConsumer>();
builder.Services.AddHostedService<UserDeletedConsumer>();
builder.Services.AddHostedService<UserRenamedConsumer>();
if (builder.Configuration.GetValue<bool>("DataReset:Enabled")) builder.Services.AddHostedService<DataResetConsumer>();
builder.Services.AddScoped<PendingOrderCanceller>();
builder.Services.AddScoped<ArticleReview>();
builder.Services.AddScoped<SellerPaymentReleaser>();
builder.Services.AddScoped<PaymentFeeRecorder>();

var jwtSigningKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("Configuration 'Jwt:SigningKey' manquante.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "collector-identity";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "collector-api";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Sans ça, JwtSecurityTokenHandler remappe "sub" vers l'URI long historique
        // (ClaimTypes.NameIdentifier) à la lecture du token : FindFirstValue(JwtRegisteredClaimNames.Sub)
        // renvoie alors toujours null, et Guid.Parse(null) lève une ArgumentNullException (500) sur
        // tout endpoint qui lit l'identité de l'appelant.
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
    .AddDbContextCheck<CatalogDbContext>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    await db.EnsureCreatedAndUpToDateAsync();
}

if (metricsPort is not null)
{
    app.Services.CollectSalesMetrics(app.Logger);
}

if (await app.RestoreDatabaseIfAskedAsync<CatalogDbContext>(args)) return;

app.UseCorrelationId();
app.UseOmniaExceptionLogging(app.Environment.IsDevelopment());

app.UseHttpMetrics();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready");
app.MapDatabaseBackup<CatalogDbContext>();

app.MapShopEndpoints();
app.MapArticleEndpoints();
app.MapArticlePhotoEndpoints();
app.MapOrderEndpoints();
app.MapPayoutEndpoints();
app.MapWalletEndpoints();
app.MapMaintenanceEndpoints();
app.MapCategoryEndpoints();
app.MapAdminArticleEndpoints();
app.MapPersonalDataEndpoints();
app.MapReviewEndpoints();
app.MapOfferEndpoints();
app.MapSellerEndpoints();
app.MapMyArticleEndpoints();

await app.RunAsync();

public partial class Program;
