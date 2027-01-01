"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { Dialog } from "@/components/Dialog";
import { ArticlePhotoImage } from "@/components/ArticlePhotoImage";
import { SellerGain } from "@/components/SellerGain";
import { StatusBadge } from "@/components/StatusBadge";
import { ArticleStatus, listMyArticles, withdrawArticle, type Article } from "@/lib/api/catalog";
import { useAuth } from "@/lib/auth-context";
import { useCommissionRate } from "@/lib/seller-gain";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

/** Le contrôle automatique répond en quelques secondes : l'état se met à jour sans recharger la page. */
const POLL_INTERVAL_MS: number = 3000;

/** L'API ne sert la page et les photos d'un article qu'après un verdict favorable. */
function onSaleOrSold(article: Article): boolean {
  return article.status === ArticleStatus.Published || article.status === ArticleStatus.Sold;
}

function WithdrawDialog({ article, onDone, onClose }: Readonly<{ article: Article; onDone: () => void; onClose: () => void }>) {
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  async function confirm(): Promise<void> {
    setError(null);
    setPending(true);
    try {
      await withdrawArticle(await getToken(), article.id);
      onDone();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Impossible de retirer l'article.");
      setPending(false);
    }
  }

  return (
    <Dialog title="Retirer cet article ?" busy={pending} onClose={onClose}>
      <div className="flex flex-col gap-4">
        <p>« {article.title} » ne sera plus en vente. Pour le vendre à nouveau, il faudra le remettre en ligne.</p>
        {error && (
          <p role="alert" className="alert">
            {error}
          </p>
        )}
        <div className="flex flex-wrap justify-end gap-3">
          <button type="button" disabled={pending} onClick={onClose} className="btn-quiet">
            Annuler
          </button>
          <button type="button" disabled={pending} onClick={confirm} className="btn">
            {pending ? "Un instant…" : "Retirer"}
          </button>
        </div>
      </div>
    </Dialog>
  );
}

function MyArticle({ article, rate, onWithdraw }: Readonly<{ article: Article; rate: number | null; onWithdraw: () => void }>) {
  const editable: boolean = article.status === ArticleStatus.Published || article.status === ArticleStatus.Rejected;
  const visible: boolean = onSaleOrSold(article);
  return (
    <li className="row flex items-center justify-between gap-4">
      {visible && article.photos.length > 0 && (
        <div className="stage size-16 shrink-0">
          <ArticlePhotoImage article={article} photo={article.photos[0]} alt="" className="h-full w-full object-cover" />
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
          <SellerGain price={article.price} rate={rate} />
        )}
        {article.status !== ArticleStatus.Sold && (
          <div className="mt-2 flex flex-wrap gap-2">
            {editable && (
              <Link href={`/mes-articles/${article.id}`} aria-label={`Modifier ${article.title}`} className="btn-quiet btn-small">
                Modifier
              </Link>
            )}
            <button type="button" aria-label={`Retirer ${article.title}`} onClick={onWithdraw} className="btn-quiet btn-small">
              Retirer
            </button>
          </div>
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
  const withdrawnIds = useRef<Set<string>>(new Set());
  const [withdrawing, setWithdrawing] = useState<Article | null>(null);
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
        // Une lecture lancée avant le retrait contient encore l'article.
        setArticles(loaded.filter((a: Article) => !withdrawnIds.current.has(a.id)));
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
            <MyArticle key={article.id} article={article} rate={rate} onWithdraw={() => setWithdrawing(article)} />
          ))}
        </ul>
      )}
      {withdrawing && (
        <WithdrawDialog
          article={withdrawing}
          onClose={() => setWithdrawing(null)}
          onDone={() => {
            withdrawnIds.current.add(withdrawing.id);
            setArticles((shown: Article[] | null) => shown?.filter((a: Article) => a.id !== withdrawing.id) ?? null);
            setWithdrawing(null);
          }}
        />
      )}
    </div>
  );
}
