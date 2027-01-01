"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import {
  listCategories,
  listParcelSizes,
  publishArticle,
  updateArticle,
  type Article,
  type Category,
  type CreateArticleInput,
  type ParcelSize,
} from "@/lib/api/catalog";
import { useAuth } from "@/lib/auth-context";
import { MAX_PHOTOS, preparePhoto } from "@/lib/photo";
import { commission, sellerGain, useCommissionRate } from "@/lib/seller-gain";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };

/** Mise en vente, ou modification de `article` quand il est fourni. */
export function ArticleForm({ article }: Readonly<{ article?: Article }>) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [categories, setCategories] = useState<Category[]>([]);
  const [parcelSizes, setParcelSizes] = useState<ParcelSize[]>([]);
  const [title, setTitle] = useState<string>(article?.title ?? "");
  const [description, setDescription] = useState<string>(article?.description ?? "");
  const [price, setPrice] = useState<string>(article ? String(article.price) : "");
  const [chosenSize, setChosenSize] = useState<string>("");
  const [categoryId, setCategoryId] = useState<string>(article?.categoryId ?? "");
  const [photos, setPhotos] = useState<File[]>([]);
  const [submitting, setSubmitting] = useState<boolean>(false);
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    listCategories()
      .then(setCategories)
      .catch((err: Error) => setFormError(`${t(err.message)} ${t("Rechargez la page.")}`));
    listParcelSizes()
      .then(setParcelSizes)
      .catch((err: Error) => setFormError(`${t(err.message)} ${t("Rechargez la page.")}`));
  }, [t]);

  // L'article ne garde que les frais de port, et chaque taille a les siens.
  const currentSize: string = parcelSizes.find((size: ParcelSize) => size.shippingCost === article?.shippingCost)?.code ?? "";
  const parcelSize: string = chosenSize || currentSize;
  const commissionRate: number | null = useCommissionRate();
  const gain: number | null =
    commissionRate !== null && Number(price) > 0 ? sellerGain(Number(price), commissionRate) : null;

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setFormError(null);
    if (photos.length > MAX_PHOTOS) {
      setFormError(t("{0} photos au maximum.", MAX_PHOTOS));
      return;
    }
    setSubmitting(true);
    try {
      const input: CreateArticleInput = {
        title,
        description,
        price: Number(price),
        parcelSize,
        categoryId,
        photos: await Promise.all(photos.map(preparePhoto)),
      };
      const token: string = await getToken();
      if (article) await updateArticle(token, article.id, input);
      else await publishArticle(token, input);
      router.push("/mes-articles");
    } catch (err) {
      setFormError(err instanceof Error ? err.message : "Impossible de soumettre l'article.");
      setSubmitting(false);
    }
  }

  return (
    <form onSubmit={handleSubmit} className="panel grid grid-cols-1 gap-3 sm:grid-cols-2">
      <label className="label sm:col-span-2">
        {t("Titre")}{" "}
        <input
          required
          maxLength={200}
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          className="field"
        />
      </label>
      <label className="label sm:col-span-2">
        {t("Description")}{" "}
        <textarea
          required
          minLength={10}
          maxLength={4000}
          value={description}
          onChange={(e) => setDescription(e.target.value)}
          className="field"
        />
      </label>
      <label className="label">
        {t("Prix (€)")}{" "}
        <input
          type="number"
          min="0.01"
          max="50000"
          step="0.01"
          required
          value={price}
          onChange={(e) => setPrice(e.target.value)}
          className="field"
        />
      </label>
      <div className="label sm:col-span-2">
        <label htmlFor="parcel-size">{t("Taille du colis")}</label>
        <select
          id="parcel-size"
          aria-describedby="parcel-size-help"
          required
          value={parcelSize}
          onChange={(e) => setChosenSize(e.target.value)}
          className="field"
        >
          <option value="" disabled>
            {t("Choisir une taille")}
          </option>
          {parcelSizes.map((size: ParcelSize) => (
            <option key={size.code} value={size.code}>
              {t(size.name)}, {t(size.description)} ({currency.format(size.shippingCost)})
            </option>
          ))}
        </select>
        <p id="parcel-size-help" className="text-xs text-muted">
          {t("Colis emballé. Si les dimensions ou le poids dépassent, prenez la taille au-dessus. Les frais de port, payés par l'acheteur, en découlent.")}
        </p>
      </div>
      <label className="label sm:col-span-2">
        {t("Catégorie")}{" "}
        <select
          required
          value={categoryId}
          onChange={(e) => setCategoryId(e.target.value)}
          className="field"
        >
          <option value="" disabled>
            {t("Choisir une catégorie")}
          </option>
          {categories.map((category: Category) => (
            <option key={category.id} value={category.id}>
              {t(category.name)}
            </option>
          ))}
        </select>
      </label>
      <label className="label sm:col-span-2">
        {article ? t("Nouvelles photos (1 à {0}), sinon les actuelles sont gardées", MAX_PHOTOS) : t("Photos (1 à {0})", MAX_PHOTOS)}{" "}
        <input
          type="file"
          accept="image/jpeg,image/png,image/webp"
          multiple
          required={!article}
          onChange={(e) => setPhotos(Array.from(e.target.files ?? []))}
          className="field"
        />
      </label>
      <div role="status" className="rounded-lg border border-line bg-background p-4 text-sm sm:col-span-2">
        {gain === null || commissionRate === null ? (
          <p>{t("Indiquez le prix pour voir combien vous gagnez.")}</p>
        ) : (
          <>
            <p className="text-xl font-semibold">{t("Vous gagnez")}{" "}{currency.format(gain)}</p>
            <p>
              {t(
                "{0} moins {1} de commission ({2} % du prix). L'acheteur paie le port en plus.",
                currency.format(Number(price)),
                currency.format(commission(Number(price), commissionRate)),
                (commissionRate * 100).toLocaleString(locale),
              )}
            </p>
          </>
        )}
      </div>
      {article && (
        <p className="text-sm text-muted sm:col-span-2">
          {t("Un nouveau texte ou de nouvelles photos repassent par le contrôle automatique, quelques secondes en général. L'article n'est pas visible pendant ce temps.")}
        </p>
      )}
      {formError && <p role="alert" className="alert sm:col-span-2">{t(formError)}</p>}
      <button
        type="submit"
        disabled={submitting}
        className="btn sm:col-span-2"
      >
        {submitting ? t("Envoi…") : article ? t("Enregistrer") : t("Soumettre l'article")}
      </button>
    </form>
  );
}
