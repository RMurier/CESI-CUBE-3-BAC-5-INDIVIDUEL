using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Envoie le lien pour choisir un nouveau mot de passe.</summary>
public sealed class PasswordResetRequestedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<PasswordResetRequestedConsumer> logger)
    : RabbitMqConsumer<PasswordResetRequestedEvent>(options, "notification.password-reset-requested", scopeFactory, logger)
{
    protected override async Task HandleAsync(PasswordResetRequestedEvent request, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        if (request.ExpiresAt <= DateTimeOffset.UtcNow) return; // lien déjà mort : inutile de l'envoyer

        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();
        // Jeton après le # : le navigateur ne l'envoie jamais au serveur, il n'apparaît donc dans aucun journal d'accès.
        EmailContent email = new(
            "Choisissez un nouveau mot de passe",
            "Mot de passe oublié ?",
            "Vous avez demandé un nouveau mot de passe pour votre compte Collector.shop.",
            "Choisir un mot de passe",
            configuration.SiteUrl($"/nouveau-mot-de-passe#{request.ResetToken}"))
        {
            Note = "Ce lien est valable 15 minutes et ne sert qu'une fois. Si vous n'avez rien demandé, ignorez cet email : votre mot de passe ne change pas.",
        };
        await scopedServices.GetRequiredService<IEmailSender>().SendAsync(request.UserId, email, cancellationToken);
    }
}
