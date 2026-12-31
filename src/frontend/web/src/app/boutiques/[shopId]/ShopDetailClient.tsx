"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import { useAuth } from "@/lib/auth-context";
import { createArticle, getShop, listCategories, listParcelSizes, type Category, type ParcelSize, type ShopDetail } from "@/lib/api/catalog";
import { MAX_PHOTOS, preparePhoto } from "@/lib/photo";
import { StatusBadge } from "@/components/StatusBadge";

const currency = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

/** Poll court pour montrer en direct la transition PendingReview -> Published/Rejected
 * (la décision de modération arrive de manière asynchrone via RabbitMQ). */
const POLL_INTERVAL_MS = 3000;

export function ShopDetailClient({ shopId }: { shopId: string }) {
  const { auth, getToken } = useAuth();

  const [shop, setShop] = useState<ShopDetail | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [error, setError] = useState<string | null>(null);

  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [price, setPrice] = useState("");
  const [parcelSizes, setParcelSizes] = useState<ParcelSize[]>([]);
  const [parcelSize, setParcelSize] = useState<string>("");
  const [categoryId, setCategoryId] = useState("");
  const [photos, setPhotos] = useState<File[]>([]);
  // Un champ fichier ne se vide pas par son état : changer sa clé le recrée vide.
  const [photoInputKey, setPhotoInputKey] = useState(0);
  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  const refresh = useCallback(() => {
    getShop(shopId)
      .then(setShop)
      .catch((err: Error) => setError(err.message));
  }, [shopId]);

  useEffect(() => {
    refresh();
    const interval = setInterval(refresh, POLL_INTERVAL_MS);
    return () => clearInterval(interval);
  }, [refresh]);

  useEffect(() => {
    listCategories()
      .then(setCategories)
      .catch(() => setCategories([]));
    listParcelSizes()
      .then(setParcelSizes)
      .catch((err: Error) => setFormError(`${err.message} Rechargez la page.`));
  }, []);

  const isOwner = auth && shop && auth.userId === shop.sellerId;

  async function handleCreateArticle(event: FormEvent) {
    event.preventDefault();
    if (!auth) return;
    setFormError(null);
    if (photos.length > MAX_PHOTOS) {
      setFormError(`${MAX_PHOTOS} photos au maximum.`);
      return;
    }
    setSubmitting(true);
    try {
      await createArticle(await getToken(), shopId, {
        title,
        description,
        price: Number(price),
        parcelSize,
        categoryId,
        photos: await Promise.all(photos.map(preparePhoto)),
      });
      setTitle("");
      setDescription("");
      setPrice("");
      setParcelSize("");
      setCategoryId("");
      setPhotos([]);
      setPhotoInputKey((key) => key + 1);
      refresh();
    } catch (err) {
      setFormError(err instanceof Error ? err.message : "Impossible de soumettre l'article.");
    } finally {
      setSubmitting(false);
    }
  }

  if (error) return <p className="text-sm text-red-600 dark:text-red-400">{error}</p>;
  if (!shop) return <p className="text-sm text-zinc-500">Chargement de la boutique…</p>;

  return (
    <div className="flex flex-col gap-10">
      <div>
        <h1 className="text-3xl font-semibold tracking-tight">{shop.name}</h1>
        {shop.description && <p className="mt-2 text-zinc-600 dark:text-zinc-400">{shop.description}</p>}
      </div>

      {isOwner && (
        <section className="flex flex-col gap-3 rounded-xl border border-black/[.08] p-5 dark:border-white/[.145]">
          <h2 className="text-lg font-semibold">Publier un article</h2>
          <p className="text-sm text-zinc-600 dark:text-zinc-400">
            L&apos;article est d&apos;abord soumis au contrôle automatisé (Moderation) avant mise en ligne.
          </p>
          <form onSubmit={handleCreateArticle} className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <label className="flex flex-col gap-1 text-sm sm:col-span-2">
              Titre{" "}
              <input
                required
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
              />
            </label>
            <label className="flex flex-col gap-1 text-sm sm:col-span-2">
              Description{" "}
              <textarea
                required
                minLength={10}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
              />
            </label>
            <label className="flex flex-col gap-1 text-sm">
              Prix (€){" "}
              <input
                type="number"
                min="0.01"
                step="0.01"
                required
                value={price}
                onChange={(e) => setPrice(e.target.value)}
                className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
              />
            </label>
            <div className="flex flex-col gap-1 text-sm sm:col-span-2">
              <label htmlFor="parcel-size">Taille du colis</label>
              <select
                id="parcel-size"
                aria-describedby="parcel-size-help"
                required
                value={parcelSize}
                onChange={(e) => setParcelSize(e.target.value)}
                className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
              >
                <option value="" disabled>
                  Choisir une taille
                </option>
                {parcelSizes.map((size) => (
                  <option key={size.code} value={size.code}>
                    {size.name}, {size.description} ({currency.format(size.shippingCost)})
                  </option>
                ))}
              </select>
              <p id="parcel-size-help" className="text-xs text-zinc-500">
                Colis emballé. Si les dimensions ou le poids dépassent, prenez la taille au-dessus. Les frais de port, payés
                par l&apos;acheteur, en découlent.
              </p>
            </div>
            <label className="flex flex-col gap-1 text-sm sm:col-span-2">
              Catégorie{" "}
              <select
                required
                value={categoryId}
                onChange={(e) => setCategoryId(e.target.value)}
                className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
              >
                <option value="" disabled>
                  Choisir une catégorie
                </option>
                {categories.map((category) => (
                  <option key={category.id} value={category.id}>
                    {category.name}
                  </option>
                ))}
              </select>
            </label>
            <label className="flex flex-col gap-1 text-sm sm:col-span-2">
              Photos (1 à {MAX_PHOTOS}){" "}
              <input
                key={photoInputKey}
                type="file"
                accept="image/jpeg,image/png,image/webp"
                multiple
                required
                onChange={(e) => setPhotos(Array.from(e.target.files ?? []))}
                className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
              />
            </label>
            {formError && <p className="text-sm text-red-600 dark:text-red-400 sm:col-span-2">{formError}</p>}
            <button
              type="submit"
              disabled={submitting}
              className="w-fit rounded-full bg-foreground px-5 py-2 text-background transition-colors hover:bg-[#383838] disabled:opacity-50 dark:hover:bg-[#ccc] sm:col-span-2"
            >
              {submitting ? "Soumission…" : "Soumettre l'article"}
            </button>
          </form>
        </section>
      )}

      <section className="flex flex-col gap-3">
        <h2 className="text-lg font-semibold">Articles</h2>
        {shop.articles.length === 0 ? (
          <p className="text-sm text-zinc-500">Aucun article pour l&apos;instant.</p>
        ) : (
          <ul className="flex flex-col gap-2">
            {shop.articles.map((article) => (
              <li
                key={article.id}
                className="flex items-center justify-between rounded-lg border border-black/[.08] px-4 py-3 dark:border-white/[.145]"
              >
                <div>
                  <p className="font-medium">{article.title}</p>
                  <p className="text-sm text-zinc-500">{currency.format(article.price)}</p>
                </div>
                <StatusBadge status={article.status} />
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
