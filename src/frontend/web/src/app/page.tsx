"use client";

import { useEffect, useState } from "react";
import { listCategories, listPublishedArticles, type Article, type Category } from "@/lib/api/catalog";
import { useCommissionRate, useMyShopIds } from "@/lib/seller-gain";
import { ArticleCard } from "@/components/ArticleCard";

export default function CataloguePage() {
  const [articles, setArticles] = useState<Article[] | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [selectedCategoryId, setSelectedCategoryId] = useState<string>("");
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
    listPublishedArticles(selectedCategoryId || undefined)
      .then(setArticles)
      .catch((err: Error) => setError(err.message));
  }, [selectedCategoryId]);

  return (
    <div className="flex flex-col gap-8">
      <div>
        <h1 className="title">Catalogue</h1>
        <p className="mt-2 text-muted">Objets de collection entre particuliers. Le vendeur est payé quand vous avez reçu le colis.</p>
      </div>

      {categories.length > 0 && (
          <div role="group" aria-label="Filtrer par catégorie" className="flex flex-wrap gap-2">
            <button type="button" aria-pressed={selectedCategoryId === ""} onClick={() => setSelectedCategoryId("")} className="chip">
              Toutes
            </button>
            {categories.map((category: Category) => (
              <button
                key={category.id}
                type="button"
                aria-pressed={selectedCategoryId === category.id}
                onClick={() => setSelectedCategoryId(category.id)}
                className="chip"
              >
                {category.name}
              </button>
            ))}
          </div>
        )}

      {error && <p className="alert">{error}</p>}

      {articles === null && !error && <p className="text-sm text-muted">Chargement du catalogue…</p>}

      {articles !== null && articles.length === 0 && (
        <p className="text-sm text-muted">
          Aucun article en ligne pour le moment. Inscrivez-vous et devenez vendeur pour publier le premier !
        </p>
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
