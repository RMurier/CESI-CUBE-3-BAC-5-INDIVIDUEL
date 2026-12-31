"use client";

import Image from "next/image";
import Link from "next/link";
import { useEffect, useState } from "react";
import { listCategories, listPublishedArticles, type Article, type Category } from "@/lib/api/catalog";
import { useCommissionRate, useMyShopIds } from "@/lib/seller-gain";
import { ArticleCard } from "@/components/ArticleCard";

interface HeroPhoto {
  file: string;
  width: number;
  height: number;
  position: string;
}

const HERO_PHOTOS: readonly HeroPhoto[] = [
  { file: "vinyle-0.jpg", width: 900, height: 900, position: "top-0 right-0 w-[52%]" },
  { file: "gameboy-0.jpg", width: 562, height: 900, position: "top-[4%] left-[8%] w-[30%] -rotate-12" },
  { file: "nes-5.jpg", width: 900, height: 433, position: "bottom-0 left-0 w-[56%] rotate-3" },
  { file: "atari-0.jpg", width: 900, height: 525, position: "right-0 bottom-[2%] w-[46%]" },
];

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
      <section className="relative -mt-8 ml-[calc(50%-50vw)] w-screen overflow-hidden bg-sun text-ink sm:-mt-10">
        <div className="mx-auto grid max-w-7xl items-center gap-6 px-4 py-10 sm:px-6 md:grid-cols-2 md:py-14">
          <div className="flex flex-col items-start gap-5">
            <h1 className="text-4xl leading-[1.05] font-extrabold sm:text-5xl lg:text-6xl">Achetez et vendez vos objets de collection</h1>
            <p className="max-w-md text-lg">
              Consoles, vinyles, affiches, cassettes. Chaque annonce est contrôlée, et le vendeur est payé quand vous avez reçu le colis.
            </p>
            <div className="flex flex-wrap gap-3">
              <a href="#catalogue" className="inline-flex min-h-12 items-center rounded-lg bg-ink px-6 font-semibold text-white hover:bg-black">
                Voir les articles
              </a>
              <Link href="/compte" className="inline-flex min-h-12 items-center rounded-lg border-2 border-ink px-6 font-semibold hover:bg-ink hover:text-white">
                Vendre un objet
              </Link>
            </div>
          </div>
          {/* Photos détourées sur fond blanc : la multiplication les pose directement sur le jaune. */}
          <div className="relative mx-auto aspect-[5/4] w-full max-w-xl">
            {HERO_PHOTOS.map((photo: HeroPhoto) => (
              <Image
                key={photo.file}
                unoptimized
                preload
                src={`/demo/photos/${photo.file}`}
                alt=""
                width={photo.width}
                height={photo.height}
                className={`absolute mix-blend-multiply ${photo.position}`}
              />
            ))}
          </div>
        </div>
      </section>

      <div id="catalogue" className="flex scroll-mt-4 flex-col gap-4">
        <h2 className="title">Catalogue</h2>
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
      </div>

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
