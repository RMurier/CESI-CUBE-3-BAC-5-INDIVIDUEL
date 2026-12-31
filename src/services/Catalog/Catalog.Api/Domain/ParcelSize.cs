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
        new("small", "Petit", "25 × 18 × 5 cm et 500 g maximum : cartes, cassette, pin's", 4.90m),
        new("medium", "Moyen", "40 × 30 × 20 cm et 2 kg maximum : figurine, baskets, vinyle", 7.90m),
        new("large", "Grand", "80 × 40 × 40 cm et 10 kg maximum : console, affiche en tube, lot", 14.90m),
        new("extra-large", "Très grand", "120 × 60 × 60 cm et 30 kg maximum : borne, meuble, enseigne", 24.90m),
    ];

    public static ParcelSize? Find(string? code) => All.SingleOrDefault(size => size.Code == code);
}
