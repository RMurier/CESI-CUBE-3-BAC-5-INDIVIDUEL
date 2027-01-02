"use client";

import { useCallback, useEffect, useRef, useState, type ReactElement } from "react";
import { decideArticle, listAdminArticles, listArticlesToReview, loadArticlePhoto, removeArticle, type AdminArticle } from "@/lib/api/admin";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

type Run = (action: (token: string) => Promise<void>) => Promise<void>;
type Act = (id: string, confirmation: string, action: (token: string) => Promise<void>) => Promise<void>;

const RECENT_COUNT: number = 10;

function verdictOf(article: AdminArticle, t: I18n["t"]): string {
  if (article.status === "Rejected") return t("Refusé : {0}", article.rejectionReason ? t(article.rejectionReason) : "");
  if (article.status === "PendingReview") return t("En cours de contrôle");
  return article.status === "Removed" ? t("Retiré") : t("Accepté");
}

function ReviewPhoto({ articleId, photoId }: Readonly<{ articleId: string; photoId: string }>): ReactElement {
  const { t }: I18n = useI18n();
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [url, setUrl] = useState<string | null>(null);
  const [failed, setFailed] = useState<boolean>(false);
  // getToken change à chaque rendu : le garder en ref évite de recharger la photo.
  const latestGetToken = useRef(getToken);
  useEffect(() => {
    latestGetToken.current = getToken;
  });

  useEffect(() => {
    let active: boolean = true;
    let created: string | null = null;
    async function load(): Promise<void> {
      try {
        const photo: Blob = await loadArticlePhoto(await latestGetToken.current(), articleId, photoId);
        if (!active) return;
        created = URL.createObjectURL(photo);
        setUrl(created);
      } catch {
        if (active) setFailed(true);
      }
    }
    void load();
    return () => {
      active = false;
      if (created) URL.revokeObjectURL(created);
    };
  }, [articleId, photoId]);

  return (
    <div className="stage size-24 shrink-0">
      {/* eslint-disable-next-line @next/next/no-img-element -- image locale (blob), rien à optimiser */}
      {url && <img src={url} alt={t("Photo de l'article")} className="h-full w-full object-cover" />}
      {failed && <p className="p-2 text-xs text-muted">{t("Photo indisponible")}</p>}
    </div>
  );
}

/** Le contrôle automatique décide seul ; ici, les articles sur lesquels il doute, puis les derniers créés. */
export function ArticleReviewPanel({ run, busyId, act }: Readonly<{ run: Run; busyId: string | null; act: Act }>): ReactElement {
  const { t, locale }: I18n = useI18n();
  const [toReview, setToReview] = useState<AdminArticle[] | null>(null);
  const [recent, setRecent] = useState<AdminArticle[]>([]);

  const load = useCallback(async (token: string): Promise<void> => {
    const [waiting, all]: [AdminArticle[], AdminArticle[]] = await Promise.all([listArticlesToReview(token), listAdminArticles(token)]);
    setToReview(waiting);
    setRecent(all.filter((a: AdminArticle) => !(a.status === "PendingReview" && a.reviewReason)).slice(0, RECENT_COUNT));
  }, []);

  useEffect(() => {
    void run(load);
  }, [run, load]);

  function decide(article: AdminArticle, decision: "approve" | "reject"): Promise<void> {
    const question: string =
      decision === "approve" ? t("Mettre « {0} » en ligne ?", article.title) : t("Refuser « {0} » ? Le vendeur verra le motif.", article.title);
    return act(article.id, question, async (token: string): Promise<void> => {
      await decideArticle(token, article.id, decision);
      await load(token);
    });
  }

  function remove(article: AdminArticle): Promise<void> {
    return act(article.id, t("Retirer « {0} » de la vente ? Une commande en attente sera annulée.", article.title), async (token: string): Promise<void> => {
      await removeArticle(token, article.id);
      await load(token);
    });
  }

  return (
    <>
      <section className="flex flex-col gap-4 panel">
        <h2 className="subtitle">{t("Articles à vérifier")}</h2>
        {toReview?.length === 0 && <p className="text-sm text-muted">{t("Rien à vérifier : le contrôle automatique a tout traité.")}</p>}
        <ul className="flex flex-col divide-y divide-line">
          {toReview?.map((a: AdminArticle) => (
            <li key={a.id} className="flex flex-col gap-3 py-3 text-sm">
              <p className="font-semibold">
                {a.title} · {a.price.toLocaleString(locale, { style: "currency", currency: "EUR" })}
              </p>
              <p className="text-muted">{a.shopName}</p>
              <p>{t("Doute : {0}", t(a.reviewReason ?? ""))}</p>
              <p className="whitespace-pre-line">{a.description}</p>
              <div className="flex flex-wrap gap-2">
                {a.photoIds.map((photoId: string) => (
                  <ReviewPhoto key={photoId} articleId={a.id} photoId={photoId} />
                ))}
              </div>
              <div className="flex flex-wrap gap-2">
                <button type="button" className="btn btn-small" disabled={busyId !== null} aria-label={t("Accepter {0}", a.title)} onClick={() => decide(a, "approve")}>
                  {t("Accepter")}
                </button>
                <button type="button" className="btn-quiet btn-small" disabled={busyId !== null} aria-label={t("Refuser {0}", a.title)} onClick={() => decide(a, "reject")}>
                  {t("Refuser")}
                </button>
              </div>
            </li>
          ))}
        </ul>
      </section>
      <section className="flex flex-col gap-4 panel">
        <h2 className="subtitle">{t("Derniers articles créés")}</h2>
        <ul className="flex flex-col divide-y divide-line">
          {recent.map((a: AdminArticle) => (
            <li key={a.id} className="flex items-center gap-4 py-3 text-sm">
              {a.photoIds.length > 0 && <ReviewPhoto articleId={a.id} photoId={a.photoIds[0]} />}
              <div className="min-w-0 flex-1">
                <p className="font-semibold">{a.title}</p>
                <p className="text-muted">{a.shopName}</p>
                <p>{a.status === "Sold" ? t("Vendu") : verdictOf(a, t)}</p>
              </div>
              {(a.status === "Published" || a.status === "PendingReview") && (
                <button type="button" className="btn-quiet btn-small" disabled={busyId !== null} aria-label={t("Retirer l'article {0}", a.title)} onClick={() => remove(a)}>
                  {t("Retirer")}
                </button>
              )}
            </li>
          ))}
        </ul>
      </section>
    </>
  );
}
