"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArticleStatus, getArticle, getSeller, type Article, type Seller } from "@/lib/api/catalog";
import { useCommissionRate, useMyShopIds } from "@/lib/seller-gain";
import { ArticlePhotoImage } from "@/components/ArticlePhotoImage";
import { BuyButton } from "@/components/BuyButton";
import { ContactSellerButton } from "@/components/ContactSellerButton";
import { MakeOfferButton } from "@/components/MakeOfferButton";
import { Rating } from "@/components/Rating";
import { SellerGain } from "@/components/SellerGain";
import { StatusBadge } from "@/components/StatusBadge";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };
const DATE_FORMAT: Intl.DateTimeFormatOptions = { dateStyle: "medium", timeStyle: "short" };

export function ArticleDetailClient({ id }: { id: string }) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, DATE_FORMAT);
  const [article, setArticle] = useState<Article | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [seller, setSeller] = useState<Seller | null>(null);
  const commissionRate: number | null = useCommissionRate();
  const myShopIds: ReadonlySet<string> = useMyShopIds();

  useEffect(() => {
    getArticle(id)
      .then(setArticle)
      .catch((err: Error) => setError(err.message));
  }, [id]);

  // Le nom du vendeur est un complément : la page reste utilisable sans lui.
  useEffect(() => {
    getSeller(id)
      .then(setSeller)
      .catch(() => setSeller(null));
  }, [id]);

  if (error) return <p className="alert">{t(error)}</p>;
  if (!article) return <p className="text-sm text-muted">{t("Chargement de l'article…")}</p>;

  // L'API ne sert les photos qu'après un verdict favorable.
  const isMine: boolean = myShopIds.has(article.shopId);
  const showPhotos: boolean = article.status === ArticleStatus.Published || article.status === ArticleStatus.Sold;

  return (
    <article className="grid items-start gap-8 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)] lg:gap-12">
      {showPhotos && article.photos.length > 0 ? (
        <ul className="grid grid-cols-3 gap-3 sm:gap-4">
          {article.photos.map((photo, index) => (
            <li key={photo.id} className={`stage ${index === 0 ? "col-span-3 mx-auto w-fit" : "aspect-square"}`}>
              <ArticlePhotoImage
                article={article}
                photo={photo}
                alt={t("{0}, photo {1} sur {2}", article.title, index + 1, article.photos.length)}
                className={index === 0 ? "h-auto max-h-[70vh] w-auto max-w-full" : "h-full w-full object-cover"}
              />
            </li>
          ))}
        </ul>
      ) : (
        <div className="stage flex aspect-[4/3] items-center justify-center p-6 text-center font-semibold text-ink">
          {showPhotos ? t("Pas de photo") : t("Les photos s'affichent une fois l'article en ligne.")}
        </div>
      )}

      <div className="flex flex-col gap-6 lg:sticky lg:top-6">
        <div className="flex flex-col items-start gap-3">
          <StatusBadge status={article.status} />
          <h1 className="title">{article.title}</h1>
          {seller && (
            <p className="text-sm text-muted">
              {t("Vendu par")}{" "}<Link href={`/vendeurs/${seller.sellerId}`} className="link font-semibold">
                {seller.shopName}
              </Link>
              {t(", vendeur particulier")}{" "}
              <span className="block">
                <Rating reputation={seller.reputation} />
              </span>
            </p>
          )}
        </div>

        <p className="text-3xl font-bold">
          {currency.format(article.price)}{" "}
          <span className="block text-base font-medium text-muted">+ {currency.format(article.shippingCost)}{" "}{t("de frais de port")}</span>
        </p>

        {commissionRate !== null && article.status !== ArticleStatus.Rejected && isMine && (
          <SellerGain price={article.price} rate={commissionRate} />
        )}

        {article.rejectionReason && <p className="alert">{t("Motif du rejet :")}{" "}{t(article.rejectionReason)}</p>}

        {showPhotos && !isMine && (
          <div className="flex flex-wrap items-start gap-3">
            {article.status === ArticleStatus.Published && <BuyButton articleId={article.id} />}
            {article.status === ArticleStatus.Published && <MakeOfferButton article={article} />}
            <ContactSellerButton articleId={article.id} />
          </div>
        )}

        <p className="max-w-prose whitespace-pre-line">{article.description}</p>

        <dl className="grid grid-cols-2 gap-4 border-t border-line pt-4 text-sm">
          <div>
            <dt className="text-muted">{t("Soumis le")}</dt>
            <dd className="font-semibold">{dateFormat.format(new Date(article.submittedAt))}</dd>
          </div>
          {article.publishedAt && (
            <div>
              <dt className="text-muted">{t("Publié le")}</dt>
              <dd className="font-semibold">{dateFormat.format(new Date(article.publishedAt))}</dd>
            </div>
          )}
        </dl>
      </div>
    </article>
  );
}
