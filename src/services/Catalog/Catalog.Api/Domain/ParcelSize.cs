namespace Catalog.Api.Domain;

/// <summary>
/// Taille de colis choisie par le vendeur. Elle fixe les frais de port : le vendeur ne les saisit jamais,
/// ce qui évite de cacher une partie du prix dans le port. Tarifs forfaitaires de Collector, pas ceux d'un
/// transporteur ; un changement ne touche que les articles créés ensuite.
/// </summary>
public sealed record ParcelSize(string Code, string Name, string Description, decimal ShippingCost)
{
    public static readonly IReadOnlyList<ParcelSize> All =
    [
        new("small", "Petit", "jusqu'à 500 g : cartes, cassette, pin's", 4.90m),
        new("medium", "Moyen", "jusqu'à 2 kg : figurine, baskets, poster roulé", 7.90m),
        new("large", "Grand", "jusqu'à 10 kg : console, coffret, lot", 14.90m),
        new("extra-large", "Très grand", "jusqu'à 30 kg : borne, meuble, enseigne", 24.90m),
    ];

    public static ParcelSize? Find(string? code) => All.SingleOrDefault(size => size.Code == code);
}
