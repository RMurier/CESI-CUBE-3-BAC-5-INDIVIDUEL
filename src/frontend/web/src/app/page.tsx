"use client";

import { useEffect, useState } from "react";
import { listCategories, listPublishedArticles, type Article, type Category } from "@/lib/api/catalog";
import { useCommissionRate, useMyShopIds } from "@/lib/seller-gain";
import { ArticleCard } from "@/components/ArticleCard";
import { ForYou } from "@/components/ForYou";
import { useI18n, type I18n } from "@/lib/i18n";

const SEARCH_DELAY_MS: number = 300;

export default function CataloguePage() {
  const { t }: I18n = useI18n();
  const [articles, setArticles] = useState<Article[] | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [selectedCategoryId, setSelectedCategoryId] = useState<string>("");
  const [search, setSearch] = useState<string>("");
  const [minPrice, setMinPrice] = useState<string>("");
  const [maxPrice, setMaxPrice] = useState<string>("");
  const filtered: boolean = [selectedCategoryId, search, minPrice, maxPrice].some((value: string) => value.trim() !== "");
  const [error, setError] = useState<string | null>(null);
  const commissionRate: number | null = useCommissionRate();
  const myShopIds: ReadonlySet<string> = useMyShopIds();

  useEffect(() => {
    listCategories()
      .then(setCategories)
      .catch(() => setCategories([])); // non bloquant : le catalogue reste consultable sans filtre
  }, []);

  useEffect(() => {
    // Pas de setArticles(null) synchrone ici (react-hooks/set-state-in-effect) : le catalogue
    // précédent reste affiché jusqu'à l'arrivée du nouveau filtre plutôt qu'un flash de chargement.
    let active: boolean = true;
    // On attend la fin de la frappe, et une réponse arrivée trop tard ne remplace pas la plus récente.
    const timer: ReturnType<typeof setTimeout> = setTimeout(
      () => {
        listPublishedArticles({ categoryId: selectedCategoryId, q: search, minPrice, maxPrice })
          .then((found: Article[]) => {
            if (!active) return;
            setArticles(found);
            setError(null);
          })
          .catch((err: Error) => active && setError(err.message));
      },
      search || minPrice || maxPrice ? SEARCH_DELAY_MS : 0,
    );
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [selectedCategoryId, search, minPrice, maxPrice]);

  function clearFilters(): void {
    setSelectedCategoryId("");
    setSearch("");
    setMinPrice("");
    setMaxPrice("");
  }

  return (
    <div className="flex flex-col gap-8">
      <div>
        <h1 className="title">{t("Catalogue")}</h1>
        <p className="mt-2 text-muted">{t("Objets de collection entre particuliers. Le vendeur est payé quand vous avez reçu le colis.")}</p>
      </div>

      {!filtered && <ForYou />}

      <div className="flex flex-col gap-4">
        <div role="search" className="grid grid-cols-2 gap-3 sm:grid-cols-[minmax(0,1fr)_8rem_8rem]">
          <label className="label col-span-2 sm:col-span-1">
            {t("Rechercher")}{" "}
            <input
              type="search"
              maxLength={100}
              placeholder={t("Console, vinyle, figurine…")}
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="field"
            />
          </label>
          <label className="label">
            {t("Prix min (€)")}{" "}
            <input type="number" min="0" step="any" value={minPrice} onChange={(e) => setMinPrice(e.target.value)} className="field" />
          </label>
          <label className="label">
            {t("Prix max (€)")}{" "}
            <input type="number" min="0" step="any" value={maxPrice} onChange={(e) => setMaxPrice(e.target.value)} className="field" />
          </label>
        </div>

      {categories.length > 0 && (
          <div role="group" aria-label={t("Filtrer par catégorie")} className="flex flex-wrap gap-2">
            <button type="button" aria-pressed={selectedCategoryId === ""} onClick={() => setSelectedCategoryId("")} className="chip">
              {t("Toutes")}
            </button>
            {categories.map((category: Category) => (
              <button
                key={category.id}
                type="button"
                aria-pressed={selectedCategoryId === category.id}
                onClick={() => setSelectedCategoryId(category.id)}
                className="chip"
              >
                {t(category.name)}
              </button>
            ))}
          </div>
        )}
      </div>

      {error && <p className="alert">{t(error)}</p>}

      {articles === null && !error && <p className="text-sm text-muted">{t("Chargement du catalogue…")}</p>}

      {articles !== null && articles.length === 0 && (
        <div role="status" className="flex flex-col items-start gap-3 text-sm text-muted">
          {filtered ? (
            <>
              <p>{t("Aucun article ne correspond à votre recherche.")}</p>
              <button type="button" onClick={clearFilters} className="btn-quiet">
                {t("Effacer les filtres")}
              </button>
            </>
          ) : (
            <p>{t("Aucun article en ligne pour le moment. Inscrivez-vous et devenez vendeur pour publier le premier !")}</p>
          )}
        </div>
      )}

      {articles !== null && articles.length > 0 && (
        <div className="grid grid-cols-2 gap-x-4 gap-y-8 sm:grid-cols-3 sm:gap-x-6 lg:grid-cols-4">
          {articles.map((article) => (
            <ArticleCard
              key={article.id}
              article={article}
              commissionRate={myShopIds.has(article.shopId) ? commissionRate : null}
            />
          ))}
        </div>
      )}
    </div>
  );
}
