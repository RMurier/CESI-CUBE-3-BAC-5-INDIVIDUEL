"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { ArticleForm } from "@/components/ArticleForm";
import { listMyArticles, type Article } from "@/lib/api/catalog";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

export function EditArticleClient({ id }: Readonly<{ id: string }>) {
  const { t }: I18n = useI18n();
  const { auth, loading, getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [article, setArticle] = useState<Article | null>(null);
  const [error, setError] = useState<string | null>(null);
  const userId: string | undefined = auth?.userId;

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  useEffect(() => {
    if (!userId) return;
    getToken()
      .then(listMyArticles)
      .then((mine: Article[]) => {
        const found: Article | undefined = mine.find((a: Article) => a.id === id);
        if (found) setArticle(found);
        else setError("Cet article n'existe plus ou n'est pas à vous.");
      })
      .catch((err: Error) => setError(err.message));
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id, userId]);

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="title">{t("Modifier l'article")}</h1>
        <Link href="/mes-articles" className="link text-sm">
          {t("Voir mes articles")}
        </Link>
      </div>
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
      {!article && !error && <p className="text-sm text-muted">{t("Chargement…")}</p>}
      {article && <ArticleForm article={article} />}
    </div>
  );
}
