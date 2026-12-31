"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { ArticlePhotoImage } from "@/components/ArticlePhotoImage";
import { SellerGain } from "@/components/SellerGain";
import { StatusBadge } from "@/components/StatusBadge";
import { ArticleStatus, listMyArticles, type Article } from "@/lib/api/catalog";
import { useAuth } from "@/lib/auth-context";
import { useCommissionRate } from "@/lib/seller-gain";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

/** Le contrôle automatique répond en quelques secondes : l'état se met à jour sans recharger la page. */
const POLL_INTERVAL_MS: number = 3000;

/** L'API ne sert la page et les photos d'un article qu'après un verdict favorable. */
function onSaleOrSold(article: Article): boolean {
  return article.status === ArticleStatus.Published || article.status === ArticleStatus.Sold;
}

function MyArticle({ article, rate }: Readonly<{ article: Article; rate: number | null }>) {
  const visible: boolean = onSaleOrSold(article);
  return (
    <li className="row flex items-center justify-between gap-4">
      {visible && article.photos.length > 0 && (
        <div className="stage size-16 shrink-0">
          <ArticlePhotoImage article={article} photo={article.photos[0]} alt="" className="h-full w-full object-contain p-1" />
        </div>
      )}
      <div className="flex min-w-0 flex-1 flex-col gap-1">
        {visible ? (
          <Link href={`/articles/${article.id}`} className="font-semibold hover:underline">
            {article.title}
          </Link>
        ) : (
          <p className="font-semibold">{article.title}</p>
        )}
        <p className="text-sm text-muted">{currency.format(article.price)}</p>
        {article.rejectionReason && <p className="text-sm text-danger">{article.rejectionReason}</p>}
        {rate !== null && article.status !== ArticleStatus.Rejected && (
          <SellerGain price={article.price} shippingCost={article.shippingCost} rate={rate} />
        )}
      </div>
      <StatusBadge status={article.status} />
    </li>
  );
}

export default function MyArticlesPage() {
  const { auth, loading, getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [articles, setArticles] = useState<Article[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const rate: number | null = useCommissionRate();
  const userId: string | undefined = auth?.userId;

  // getToken change à chaque rendu : le garder en ref évite de relancer la boucle.
  const latestGetToken = useRef(getToken);
  useEffect(() => {
    latestGetToken.current = getToken;
  });

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  useEffect(() => {
    if (!userId) return;
    let active: boolean = true;
    async function refresh(): Promise<void> {
      if (document.hidden) return;
      try {
        const loaded: Article[] = await listMyArticles(await latestGetToken.current());
        if (!active) return;
        setArticles(loaded);
        setError(null);
      } catch (err) {
        if (active) setError(err instanceof Error ? err.message : "Impossible de charger vos articles.");
      }
    }
    void refresh();
    const interval: ReturnType<typeof setInterval> = setInterval(refresh, POLL_INTERVAL_MS);
    return () => {
      active = false;
      clearInterval(interval);
    };
  }, [userId]);

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="title">Mes articles</h1>
        <Link href="/vendre" className="btn">
          Vendre un article
        </Link>
      </div>
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
      {!articles && !error && <p className="text-sm text-muted">Chargement…</p>}
      {articles?.length === 0 && <p className="text-sm text-muted">Vous n&apos;avez pas encore d&apos;article.</p>}
      {articles && articles.length > 0 && (
        <ul className="flex flex-col gap-2">
          {articles.map((article: Article) => (
            <MyArticle key={article.id} article={article} rate={rate} />
          ))}
        </ul>
      )}
    </div>
  );
}
