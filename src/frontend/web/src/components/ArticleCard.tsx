import Link from "next/link";
import type { Article } from "@/lib/api/catalog";
import { ArticlePhotoImage } from "./ArticlePhotoImage";
import { SellerGain } from "./SellerGain";

const currency = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

/** @param commissionRate Fourni seulement quand l'article est à l'utilisateur : affiche ce qu'il gagnera. */
export function ArticleCard({ article, commissionRate = null }: Readonly<{ article: Article; commissionRate?: number | null }>) {
  return (
    <Link
      href={`/articles/${article.id}`}
      className="flex flex-col gap-2 rounded-xl border border-black/[.08] p-5 transition-colors hover:border-black/[.2] dark:border-white/[.145] dark:hover:border-white/[.3]"
    >
      {article.photos.length > 0 && (
        // Décorative ici : le titre qui suit nomme déjà le lien.
        <ArticlePhotoImage
          article={article}
          photo={article.photos[0]}
          alt=""
          className="aspect-4/3 w-full rounded-lg object-cover"
        />
      )}
      <h3 className="text-lg font-semibold">{article.title}</h3>
      <p className="line-clamp-2 text-sm text-zinc-600 dark:text-zinc-400">{article.description}</p>
      <div className="mt-2 flex items-baseline justify-between">
        <span className="text-xl font-semibold">{currency.format(article.price)}</span>
        <span className="text-xs text-zinc-500">+ {currency.format(article.shippingCost)} de port</span>
      </div>
      {commissionRate !== null && <SellerGain price={article.price} shippingCost={article.shippingCost} rate={commissionRate} />}
    </Link>
  );
}
