"use client";

import { sellerGain } from "@/lib/seller-gain";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };

/** Ce que le vendeur touchera. À n'afficher qu'à lui. */
export function SellerGain({ price, rate }: Readonly<{ price: number; rate: number }>) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  return (
    <p className="w-fit rounded-md bg-success-soft px-2.5 py-1 text-sm font-semibold text-success">
      {t("Vous gagnez")}{" "}{currency.format(sellerGain(price, rate))}
    </p>
  );
}
