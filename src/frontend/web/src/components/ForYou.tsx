"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArticleCard } from "@/components/ArticleCard";
import { listRecommendedArticles, type Article } from "@/lib/api/catalog";
import { listSubscriptions, type Subscription } from "@/lib/api/notification";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

interface Recommendations {
  userId: string;
  hasInterests: boolean;
  articles: Article[];
}

/** Articles choisis d'après les centres d'intérêt de la personne connectée. */
export function ForYou() {
  const { t }: I18n = useI18n();
  const { auth, getToken }: ReturnType<typeof useAuth> = useAuth();
  const userId: string | undefined = auth?.userId;
  const [loaded, setLoaded] = useState<Recommendations | null>(null);

  useEffect(() => {
    if (!userId) return;
    let active: boolean = true;
    async function load(id: string): Promise<void> {
      const token: string = await getToken();
      const keywords: string[] = (await listSubscriptions(token)).map((s: Subscription) => s.keyword);
      const articles: Article[] = keywords.length > 0 ? await listRecommendedArticles(token, keywords) : [];
      if (active) setLoaded({ userId: id, hasInterests: keywords.length > 0, articles });
    }
    load(userId).catch(() => undefined); // un complément : le catalogue reste utilisable sans lui
    return () => {
      active = false;
    };
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [userId]);

  if (!loaded || loaded.userId !== userId) return null;
  if (!loaded.hasInterests) {
    return (
      <p className="text-sm text-muted">
        <Link href="/notifications" className="link">
          {t("Choisissez vos centres d'intérêt")}
        </Link>{" "}
        {t("pour voir ici des articles faits pour vous.")}
      </p>
    );
  }
  if (loaded.articles.length === 0) return null;
  return (
    <section aria-labelledby="pour-vous" className="flex flex-col gap-4 border-b border-line pb-8">
      <div className="flex flex-wrap items-baseline justify-between gap-3">
        <h2 id="pour-vous" className="subtitle">
          {t("Pour vous")}
        </h2>
        <Link href="/notifications" className="link text-sm">
          {t("Modifier mes centres d'intérêt")}
        </Link>
      </div>
      <div className="grid grid-cols-2 gap-x-4 gap-y-8 sm:gap-x-6 lg:grid-cols-4">
        {loaded.articles.map((article: Article) => (
          <ArticleCard key={article.id} article={article} />
        ))}
      </div>
    </section>
  );
}
