"use client";

import { useEffect, useState } from "react";
import { ArticleCard } from "@/components/ArticleCard";
import { Rating } from "@/components/Rating";
import { getSellerProfile, type Article, type SellerProfile, type SellerReview } from "@/lib/api/catalog";
import { useI18n, type I18n } from "@/lib/i18n";

const MONTH_FORMAT: Intl.DateTimeFormatOptions = { month: "long", year: "numeric" };
const DATE_FORMAT: Intl.DateTimeFormatOptions = { dateStyle: "medium" };

export function SellerClient({ id }: Readonly<{ id: string }>) {
  const { t, locale }: I18n = useI18n();
  const monthFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, MONTH_FORMAT);
  const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, DATE_FORMAT);
  const [seller, setSeller] = useState<SellerProfile | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getSellerProfile(id)
      .then(setSeller)
      .catch((err: Error) => setError(err.message));
  }, [id]);

  if (error) {
    return (
      <p role="alert" className="alert">
        {t(error)}
      </p>
    );
  }
  if (!seller) return <p className="text-sm text-muted">{t("Chargement…")}</p>;

  return (
    <div className="flex flex-col gap-10">
      <header className="flex flex-col gap-1">
        <h1 className="title">{seller.name}</h1>
        <p>
          <Rating reputation={seller.reputation} />
        </p>
        <p className="text-sm text-muted">
          {t("Vend depuis")}{" "}{monthFormat.format(new Date(seller.sellerSince))}, {seller.soldCount} {seller.soldCount > 1 ? t("ventes") : t("vente")}
        </p>
      </header>

      <section aria-labelledby="en-vente" className="flex flex-col gap-4">
        <h2 id="en-vente" className="subtitle">
          {t("Articles en vente ({0})", seller.articles.length)}
        </h2>
        {seller.articles.length === 0 ? (
          <p className="text-sm text-muted">{t("Rien en vente pour le moment.")}</p>
        ) : (
          <div className="grid grid-cols-2 gap-x-4 gap-y-8 sm:gap-x-6 md:grid-cols-3 lg:grid-cols-4">
            {seller.articles.map((article: Article) => (
              <ArticleCard key={article.id} article={article} />
            ))}
          </div>
        )}
      </section>

      <section aria-labelledby="avis" className="flex flex-col gap-4">
        <h2 id="avis" className="subtitle">
          {t("Avis")}
        </h2>
        {seller.reviews.length === 0 ? (
          <p className="text-sm text-muted">{t("Pas encore d'avis.")}</p>
        ) : (
          <ul className="flex max-w-2xl flex-col">
            {seller.reviews.map((review: SellerReview, index: number) => (
              <li key={`${review.createdAt}-${index}`} className="flex flex-wrap items-baseline justify-between gap-2 border-b border-line py-3">
                <span className="font-semibold">
                  {review.rating}/5 <span aria-hidden="true">{"★".repeat(review.rating)}</span>
                </span>
                <span className="text-sm text-muted">
                  {review.articleTitle ?? t("En tant qu'acheteur")}, {dateFormat.format(new Date(review.createdAt))}
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
