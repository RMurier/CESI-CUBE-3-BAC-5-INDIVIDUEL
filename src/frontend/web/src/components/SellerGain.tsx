import { sellerGain } from "@/lib/seller-gain";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

/** Ce que le vendeur touchera. À n'afficher qu'à lui. */
export function SellerGain({ price, shippingCost, rate }: Readonly<{ price: number; shippingCost: number; rate: number }>) {
  return (
    <p className="text-sm font-medium text-green-700 dark:text-green-400">
      Vous gagnez {currency.format(sellerGain(price, shippingCost, rate))}
    </p>
  );
}
