namespace Chat.Api.Domain;

public sealed class ChatMessage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Identifiant de la <see cref="Conversation"/>, gardé en texte comme dans les bases déjà déployées.</summary>
    public required string ConversationId { get; init; }
    public required Guid SenderId { get; init; }
    public required string Content { get; init; }
    public DateTimeOffset SentAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Étape de la commande (<see cref="OrderStep"/>) annoncée dans le fil ; null pour un message écrit par quelqu'un.</summary>
    public string? OrderStep { get; init; }

    /// <summary>Supprimé par un admin (modération du chat) : le contenu d'origine est conservé pour
    /// l'audit mais n'est plus jamais renvoyé aux participants.</summary>
    public DateTimeOffset? DeletedAt { get; set; }

    public const string DeletedPlaceholder = "[message supprimé par la modération]";
    public const string ErasedPlaceholder = "[message effacé : compte supprimé]";
}
