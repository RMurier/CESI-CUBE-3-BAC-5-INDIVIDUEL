import Link from "next/link";
import type { Article } from "@/lib/api/catalog";
import { ArticlePhotoImage } from "./ArticlePhotoImage";
import { SellerGain } from "./SellerGain";

const currency = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

/** @param commissionRate Fourni seulement quand l'article est à l'utilisateur : affiche ce qu'il gagnera. */
export function ArticleCard({ article, commissionRate = null }: Readonly<{ article: Article; commissionRate?: number | null }>) {
  return (
    <Link href={`/articles/${article.id}`} className="group flex flex-col gap-3 rounded-xl">
      <div className="stage aspect-square w-full transition-colors group-hover:bg-sun">
        {article.photos.length > 0 && (
          // Décorative ici : le titre qui suit nomme déjà le lien.
          <ArticlePhotoImage article={article} photo={article.photos[0]} alt="" className="h-full w-full object-contain p-4" />
        )}
      </div>
      <div className="flex flex-col gap-1">
        <p className="text-xl font-extrabold">
          {currency.format(article.price)}{" "}
          <span className="text-sm font-medium text-muted">+ {currency.format(article.shippingCost)} de port</span>
        </p>
        <h3 className="leading-snug font-semibold group-hover:underline">{article.title}</h3>
        {commissionRate !== null && <SellerGain price={article.price} shippingCost={article.shippingCost} rate={commissionRate} />}
      </div>
    </Link>
  );
}
