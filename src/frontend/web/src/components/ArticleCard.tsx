"use client";

import Link from "next/link";
import type { Article } from "@/lib/api/catalog";
import { ArticlePhotoImage } from "./ArticlePhotoImage";
import { SellerGain } from "./SellerGain";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };

/** @param commissionRate Fourni seulement quand l'article est à l'utilisateur : affiche ce qu'il gagnera. */
export function ArticleCard({ article, commissionRate = null }: Readonly<{ article: Article; commissionRate?: number | null }>) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  return (
    <Link href={`/articles/${article.id}`} className="group flex flex-col gap-3 rounded-xl">
      <div className="stage aspect-square w-full">
        {article.photos.length > 0 && (
          // Décorative ici : le titre qui suit nomme déjà le lien.
          <ArticlePhotoImage article={article} photo={article.photos[0]} alt="" className="h-full w-full object-cover" />
        )}
      </div>
      <div className="flex flex-col gap-1">
        <p className="text-lg font-bold">
          {currency.format(article.price)}{" "}
          <span className="text-sm font-medium text-muted">+ {currency.format(article.shippingCost)}{" "}{t("de port")}</span>
        </p>
        <h3 className="leading-snug font-medium group-hover:underline">{article.title}</h3>
        {commissionRate !== null && <SellerGain price={article.price} rate={commissionRate} />}
      </div>
    </Link>
  );
}
