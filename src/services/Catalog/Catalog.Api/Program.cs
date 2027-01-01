using Prometheus;
using Catalog.Api.Contracts;
using System.Security.Claims;
using Catalog.Api.Domain;
using Catalog.Api.Endpoints;
using Catalog.Api.Payments;
using Catalog.Api.Infrastructure;
using Catalog.Api.Messaging;
using Collector.Contracts.Events;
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

app.UseCorrelationId();
app.UseOmniaExceptionLogging(app.Environment.IsDevelopment());

app.UseHttpMetrics();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready");

// --- Boutiques ---

app.MapPost("/shops", async (CreateShopRequest request, ClaimsPrincipal principal, CatalogDbContext db) =>
{
    var sellerId = Guid.Parse(principal.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)!);
    var shop = new Shop { SellerId = sellerId, Name = request.Name, Description = request.Description };
    db.Shops.Add(shop);
    await db.SaveChangesAsync();
    return Results.Created($"/shops/{shop.Id}", shop);
}).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();

app.MapGet("/shops/mine", async (ClaimsPrincipal principal, CatalogDbContext db) =>
{
    Guid sellerId = CurrentUserId(principal);
    return await db.Shops
        .Where(s => s.SellerId == sellerId)
        .OrderBy(s => s.CreatedAt)
        .Select(s => new MyShopResponse(s.Id, s.Name, s.Articles.Count(a => a.Status != ArticleStatus.Removed)))
        .ToListAsync();
}).RequireAuthorization();

app.MapGet("/shops/{id:guid}", async (Guid id, CatalogDbContext db) =>
    // Public : ni article retiré, ni texte en attente de contrôle ou refusé.
    await db.Shops
        .Include(s => s.Articles.Where(a => a.Status == ArticleStatus.Published || a.Status == ArticleStatus.Sold))
        .ThenInclude(a => a.Photos.OrderBy(p => p.Position))
        .SingleOrDefaultAsync(s => s.Id == id)
        is { } shop ? Results.Ok(shop) : Results.NotFound());

// --- Articles ---

app.MapGet("/parcel-sizes", () => ParcelSize.All);

// Le site annonce au vendeur ce qu'il gagnera : même taux que celui figé sur la commande.
app.MapGet("/commission-rate", () => new { rate = Order.CommissionRate });

app.MapPost("/shops/{shopId:guid}/articles", async (
    Guid shopId,
    CreateArticleRequest request,
    ClaimsPrincipal principal,
    CatalogDbContext db,
    IEventBus eventBus) =>
{
    var shop = await db.Shops.FindAsync(shopId);
    if (shop is null) return Results.NotFound();
    if (shop.SellerId != CurrentUserId(principal)) return Results.Forbid();
    return await SubmitArticleAsync(shop, request, db, eventBus);
}).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();

// Vente depuis le site : le vendeur ne voit pas de boutique, ses articles sont rangés sous son nom.
app.MapPost("/articles", async (CreateArticleRequest request, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus) =>
{
    Guid sellerId = CurrentUserId(principal);
    string name = principal.FindFirstValue("display_name") ?? "Vendeur";
    Shop? shop = await db.Shops.Where(s => s.SellerId == sellerId && s.Name == name).OrderBy(s => s.CreatedAt).FirstOrDefaultAsync();
    if (shop is null)
    {
        // Enregistrée avec l'article : un article refusé ne laisse rien derrière lui.
        shop = new Shop { SellerId = sellerId, Name = name };
        db.Shops.Add(shop);
    }

    return await SubmitArticleAsync(shop, request, db, eventBus);
}).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();

app.MapGet("/articles/mine", async (ClaimsPrincipal principal, CatalogDbContext db) =>
{
    Guid sellerId = CurrentUserId(principal);
    return await db.Articles.AsNoTracking()
        .Where(a => a.Status != ArticleStatus.Removed && db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == sellerId))
        .Include(a => a.Photos.OrderBy(p => p.Position))
        .OrderByDescending(a => a.SubmittedAt)
        .ToListAsync();
}).RequireAuthorization();

app.MapGet("/articles", async ([AsParameters] ArticleSearch search, CatalogDbContext db, CancellationToken cancellationToken) =>
    await search.Apply(db.Articles.Where(a => a.Status == ArticleStatus.Published))
        .Include(a => a.Photos.OrderBy(p => p.Position))
        .ToListAsync(cancellationToken));

// Centres d'intérêt de la personne, gardés par Notification et transmis par le site. Jamais ses propres articles.
app.MapGet("/articles/recommended", async (string[] keywords, ClaimsPrincipal principal, CatalogDbContext db, CancellationToken cancellationToken) =>
{
    Guid userId = CurrentUserId(principal);
    return await ArticleSearch.Recommended(db, keywords)
        .Where(a => !db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == userId))
        .Include(a => a.Photos.OrderBy(p => p.Position))
        .OrderByDescending(a => a.PublishedAt)
        .Take(4)
        .ToListAsync(cancellationToken);
}).RequireAuthorization();

// Un texte pas encore contrôlé, ou refusé, n'est lisible que par son vendeur.
app.MapGet("/articles/{id:guid}", async (Guid id, ClaimsPrincipal principal, CatalogDbContext db) =>
{
    Guid? userId = principal.Identity?.IsAuthenticated == true ? CurrentUserId(principal) : null;
    Article? article = await db.Articles.Include(a => a.Photos.OrderBy(p => p.Position)).SingleOrDefaultAsync(a => a.Id == id
        && (a.Status == ArticleStatus.Published || a.Status == ArticleStatus.Sold
            || (a.Status != ArticleStatus.Removed && db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == userId))));
    return article is null ? Results.NotFound() : Results.Ok(article);
});

// Appelé par Chat pour savoir à qui adresser un message (et par la page de l'article : données publiques).
app.MapGet("/articles/{id:guid}/seller", async (Guid id, CatalogDbContext db) =>
    await db.Articles
        .Where(a => a.Id == id && (a.Status == ArticleStatus.Published || a.Status == ArticleStatus.Sold))
        .Join(db.Shops, a => a.ShopId, s => s.Id, (a, s) => new ArticleSellerResponse(a.Title, s.SellerId, s.Name))
        .SingleOrDefaultAsync()
        is { } seller
            ? Results.Ok(seller with { Reputation = await ReviewEndpoints.ReadReputationAsync(db, seller.SellerId, CancellationToken.None) })
            : Results.NotFound());

app.MapPut("/articles/{id:guid}/price", async (
    Guid id,
    UpdatePriceRequest request,
    ClaimsPrincipal principal,
    CatalogDbContext db,
    IEventBus eventBus) =>
{
    Article? article = await db.Articles.Include(a => a.Photos.OrderBy(p => p.Position)).SingleOrDefaultAsync(a => a.Id == id);
    if (article is null or { Status: ArticleStatus.Removed }) return Results.NotFound();

    var owner = await db.Shops.Where(sh => sh.Id == article.ShopId).Select(sh => sh.SellerId).SingleAsync();
    if (owner != CurrentUserId(principal)) return Results.Forbid();

    if (article.Status == ArticleStatus.Sold) return Results.Conflict(new { message = "Cet article est vendu." });
    if (!MyArticleEndpoints.IsValidPrice(request.NewPrice)) return Results.BadRequest(new { message = "Prix invalide." });

    var previousPrice = article.Price;
    article.Price = request.NewPrice;
    await db.SaveChangesAsync();

    await eventBus.PublishAsync(new PriceChangedEvent(article.Id, article.Title, previousPrice, article.Price, DateTimeOffset.UtcNow));

    return Results.Ok(article);
}).RequireAuthorization();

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

static Guid CurrentUserId(ClaimsPrincipal principal) =>
    Guid.Parse(principal.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)!);

static async Task<IResult> SubmitArticleAsync(Shop shop, CreateArticleRequest request, CatalogDbContext db, IEventBus eventBus)
{
    if (ArticlePhotoValidator.Validate(request.Photos) is { } photoError)
    {
        return Results.BadRequest(new { message = photoError });
    }

    if (ParcelSize.Find(request.ParcelSize) is not { } parcelSize)
    {
        return Results.BadRequest(new { message = "Choisissez une taille de colis." });
    }

    if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId))
    {
        return Results.BadRequest(new { message = "Catégorie introuvable." });
    }

    var article = new Article
    {
        ShopId = shop.Id,
        Title = request.Title,
        Description = request.Description,
        Price = request.Price,
        ShippingCost = parcelSize.ShippingCost,
        CategoryId = request.CategoryId,
    };
    db.AddPhotos(article, request.Photos!);

    db.Articles.Add(article);
    await db.SaveChangesAsync();

    await eventBus.PublishAsync(new ArticleSubmittedEvent(
        article.Id, shop.Id, shop.SellerId, article.Title, article.Description,
        article.Price, article.ShippingCost, article.SubmittedAt));

    return Results.Created($"/articles/{article.Id}", article);
}


public partial class Program;
