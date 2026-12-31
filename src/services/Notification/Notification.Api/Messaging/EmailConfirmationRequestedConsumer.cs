using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Envoie l'email de confirmation d'inscription (lien vers GET /auth/confirm-email côté Identity).</summary>
public sealed class EmailConfirmationRequestedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<EmailConfirmationRequestedConsumer> logger)
    : RabbitMqConsumer<EmailConfirmationRequestedEvent>(options, "notification.email-confirmation-requested", scopeFactory, logger)
{
    protected override async Task HandleAsync(
        EmailConfirmationRequestedEvent request,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        IEmailSender emailSender = scopedServices.GetRequiredService<IEmailSender>();
        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();

        // Identity:PublicBaseUrl (externe, cliquable depuis un email), distinct d'Identity:InternalBaseUrl
        // (DNS interne au cluster, utilisé par SmtpEmailSender pour résoudre un userId -> email).
        string baseUrl = configuration["Identity:PublicBaseUrl"]
            ?? throw new InvalidOperationException("Configuration 'Identity:PublicBaseUrl' manquante.");
        string link = $"{baseUrl.TrimEnd('/')}/auth/confirm-email?token={Uri.EscapeDataString(request.ConfirmationToken)}";

        EmailContent email = new(
            "Confirmez votre adresse email",
            "Bienvenue sur Collector.shop !",
            "Votre compte est créé. Il reste une étape : confirmer que cette adresse email est bien la vôtre.",
            "Confirmer mon adresse",
            link)
        {
            Note = "Ce lien est valable 48 heures. Si vous n'êtes pas à l'origine de cette inscription, ignorez cet email.",
        };
        await emailSender.SendAsync(request.UserId, email, cancellationToken);
    }
}
