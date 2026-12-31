namespace Chat.Api.Domain;

/// <summary>Étapes d'une commande montrées dans la conversation, dans l'ordre.</summary>
public static class OrderStep
{
    public const string Paid = "Paid";
    public const string Shipped = "Shipped";
    public const string Received = "Received";

    /// <summary>Ligne d'une offre de prix dans le fil. Ce n'est pas une étape de livraison : la conversation ne la retient pas.</summary>
    public const string Offer = "Offer";

    private static readonly string[] InOrder = [Paid, Shipped, Received];

    /// <summary>Étapes qui précèdent celle-ci : un évènement en retard ne fait pas revenir en arrière.</summary>
    public static IReadOnlyList<string> Before(string step) => InOrder[..Array.IndexOf(InOrder, step)];

    /// <summary>Texte neutre, lu tel quel par l'acheteur et par le vendeur.</summary>
    public static string Describe(string step) => step switch
    {
        Paid => "Commande payée. Le colis doit être envoyé.",
        Shipped => "Le colis est parti.",
        Received => "Colis reçu. Le vendeur est payé.",
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, null),
    };
}
