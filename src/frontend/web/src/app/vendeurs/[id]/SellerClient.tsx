"use client";

import { useEffect, useState } from "react";
import { ArticleCard } from "@/components/ArticleCard";
import { Rating } from "@/components/Rating";
import { getSellerProfile, type Article, type SellerProfile, type SellerReview } from "@/lib/api/catalog";

const monthFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat("fr-FR", { month: "long", year: "numeric" });
const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat("fr-FR", { dateStyle: "medium" });

export function SellerClient({ id }: Readonly<{ id: string }>) {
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
        {error}
      </p>
    );
  }
  if (!seller) return <p className="text-sm text-muted">Chargement…</p>;

  return (
    <div className="flex flex-col gap-10">
      <header className="flex flex-col gap-1">
        <h1 className="title">{seller.name}</h1>
        <p>
          <Rating reputation={seller.reputation} />
        </p>
        <p className="text-sm text-muted">
          Vend depuis {monthFormat.format(new Date(seller.sellerSince))}, {seller.soldCount} {seller.soldCount > 1 ? "ventes" : "vente"}
        </p>
      </header>

      <section aria-labelledby="en-vente" className="flex flex-col gap-4">
        <h2 id="en-vente" className="subtitle">
          Articles en vente ({seller.articles.length})
        </h2>
        {seller.articles.length === 0 ? (
          <p className="text-sm text-muted">Rien en vente pour le moment.</p>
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
          Avis
        </h2>
        {seller.reviews.length === 0 ? (
          <p className="text-sm text-muted">Pas encore d&apos;avis.</p>
        ) : (
          <ul className="flex max-w-2xl flex-col">
            {seller.reviews.map((review: SellerReview, index: number) => (
              <li key={`${review.createdAt}-${index}`} className="flex flex-wrap items-baseline justify-between gap-2 border-b border-line py-3">
                <span className="font-semibold">
                  {review.rating}/5 <span aria-hidden="true">{"★".repeat(review.rating)}</span>
                </span>
                <span className="text-sm text-muted">
                  {review.articleTitle ?? "En tant qu'acheteur"}, {dateFormat.format(new Date(review.createdAt))}
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
