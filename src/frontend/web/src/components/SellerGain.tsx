import { sellerGain } from "@/lib/seller-gain";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

/** Ce que le vendeur touchera. À n'afficher qu'à lui. */
export function SellerGain({ price, shippingCost, rate }: Readonly<{ price: number; shippingCost: number; rate: number }>) {
  return (
    <p className="w-fit rounded-md bg-success-soft px-2.5 py-1 text-sm font-semibold text-success">
      Vous gagnez {currency.format(sellerGain(price, shippingCost, rate))}
    </p>
  );
}
