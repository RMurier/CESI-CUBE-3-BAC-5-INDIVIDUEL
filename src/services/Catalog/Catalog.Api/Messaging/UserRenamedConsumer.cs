using Catalog.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Catalog.Api.Messaging;

/// <summary>Le vendeur a changé de nom : ses articles s'affichent sous le nouveau. Les noms choisis pour les données de démonstration ne changent pas.</summary>
public sealed class UserRenamedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<UserRenamedConsumer> logger)
    : RabbitMqConsumer<UserRenamedEvent>(options, "catalog.user-renamed", scopeFactory, logger)
{
    protected override async Task HandleAsync(UserRenamedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        CatalogDbContext db = scopedServices.GetRequiredService<CatalogDbContext>();
        await db.Shops.Where(s => s.SellerId == message.UserId && s.Name == message.PreviousName)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, message.NewName), cancellationToken);
    }
}
