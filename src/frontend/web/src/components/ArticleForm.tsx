"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type CSSProperties, type FormEvent, type ReactElement, type ReactNode } from "react";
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
import { articleErrors, MAX_DESCRIPTION, MAX_TITLE, type ArticleField, type FieldError } from "@/lib/article-input";
import { useAuth } from "@/lib/auth-context";
import { MAX_PHOTOS, preparePhoto } from "@/lib/photo";
import { commission, sellerGain, useCommissionRate } from "@/lib/seller-gain";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };

interface FieldAttributes {
  id: string;
  required: boolean;
  "aria-invalid": boolean;
  "aria-describedby": string | undefined;
  onBlur: () => void;
  className: string;
}

interface FieldProps {
  name: ArticleField;
  label: string;
  error: FieldError | undefined;
  /** Saisi, autorisé, et le texte du compteur. */
  count?: readonly [used: number, max: number, text: string];
  help?: string;
  children: ReactNode;
}

/** Un champ du formulaire, avec son erreur juste en dessous. */
function Field({ name, label, error, count, help, children }: Readonly<FieldProps>): ReactElement {
  const { t }: I18n = useI18n();
  return (
    <div className={name === "price" ? "label" : "label sm:col-span-2"}>
      <label htmlFor={name}>{label}</label>
      {children}
      {(error || count) && (
        <div className="flex justify-between gap-3 text-xs">
          {error && (
            <p id={`${name}-error`} className="text-danger">
              {t(...error)}
            </p>
          )}
          {count && (
            <p id={`${name}-count`} className={`ml-auto shrink-0 tabular-nums ${count[0] > count[1] ? "font-semibold text-danger" : "text-muted"}`}>
              {t(count[2], count[0], count[1])}
            </p>
          )}
        </div>
      )}
      {help && (
        <p id={`${name}-help`} className="text-xs text-muted">
          {help}
        </p>
      )}
    </div>
  );
}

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
  const [checked, setChecked] = useState<ReadonlySet<ArticleField>>(new Set());
  const [attempted, setAttempted] = useState<boolean>(false);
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

  const errors: Partial<Record<ArticleField, FieldError>> = articleErrors(
    { title, description, price, parcelSize, categoryId, photos }, !article);
  const invalid: ArticleField[] = Object.keys(errors) as ArticleField[];
  const tooLong: Partial<Record<ArticleField, boolean>> = {
    title: title.trim().length > MAX_TITLE,
    description: description.trim().length > MAX_DESCRIPTION,
  };

  /** Pas de reproche avant la saisie : l'erreur attend que le champ soit quitté ou vidé, sauf un dépassement, signalé tout de suite. */
  function errorOf(name: ArticleField): FieldError | undefined {
    return attempted || checked.has(name) || tooLong[name] ? errors[name] : undefined;
  }

  function check(name: ArticleField): void {
    setChecked((current: ReadonlySet<ArticleField>) => new Set(current).add(name));
  }

  function change(name: ArticleField, value: string, set: (value: string) => void): void {
    set(value);
    if (value.trim() === "") check(name);
  }

  /** Attributs communs, pour que les lecteurs d'écran lisent l'erreur avec le champ. */
  function fieldProps(name: ArticleField, extra: "help" | "count" | "" = ""): FieldAttributes {
    const error: boolean = errorOf(name) !== undefined;
    const described: string = [error ? `${name}-error` : "", extra && `${name}-${extra}`].filter(Boolean).join(" ");
    return {
      id: name,
      required: name !== "photos" || !article,
      "aria-invalid": error,
      "aria-describedby": described || undefined,
      onBlur: () => check(name),
      className: "field",
    };
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setAttempted(true);
    if (invalid.length > 0) {
      document.getElementById(invalid[0])?.focus();
      return;
    }
    setFormError(null);
    setSubmitting(true);
    try {
      const input: CreateArticleInput = {
        title: title.trim(),
        description: description.trim(),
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
    <form noValidate onSubmit={handleSubmit} className="panel grid grid-cols-1 gap-3 sm:grid-cols-2">
      {!article && <p className="text-sm text-muted sm:col-span-2">{t("Tous les champs sont obligatoires.")}</p>}
      <Field name="title" label={t("Titre")} error={errorOf("title")} count={[title.trim().length, MAX_TITLE, "{0} / {1} caractères"]}>
        <input {...fieldProps("title", "count")} value={title} onChange={(e) => change("title", e.target.value, setTitle)} />
      </Field>
      <Field name="description" label={t("Description")} error={errorOf("description")} count={[description.trim().length, MAX_DESCRIPTION, "{0} / {1} caractères"]}>
        <textarea
          {...fieldProps("description", "count")}
          rows={4}
          // La zone grandit avec le texte, jusqu'à une hauteur qui laisse le compteur et l'erreur à l'écran.
          style={{ fieldSizing: "content", minHeight: "7rem", maxHeight: "20rem" } as CSSProperties}
          value={description}
          onChange={(e) => change("description", e.target.value, setDescription)}
        />
      </Field>
      <Field name="price" label={t("Prix (€)")} error={errorOf("price")}>
        <input {...fieldProps("price")} type="number" min="0.01" max="50000" step="0.01" value={price} onChange={(e) => change("price", e.target.value, setPrice)} />
      </Field>
      <Field
        name="parcelSize"
        label={t("Taille du colis")}
        error={errorOf("parcelSize")}
        help={t("Colis emballé. Si les dimensions ou le poids dépassent, prenez la taille au-dessus. Les frais de port, payés par l'acheteur, en découlent.")}
      >
        <select {...fieldProps("parcelSize", "help")} value={parcelSize} onChange={(e) => setChosenSize(e.target.value)}>
          <option value="" disabled>
            {t("Choisir une taille")}
          </option>
          {parcelSizes.map((size: ParcelSize) => (
            <option key={size.code} value={size.code}>
              {t(size.name)}, {t(size.description)} ({currency.format(size.shippingCost)})
            </option>
          ))}
        </select>
      </Field>
      <Field name="categoryId" label={t("Catégorie")} error={errorOf("categoryId")}>
        <select {...fieldProps("categoryId")} value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
          <option value="" disabled>
            {t("Choisir une catégorie")}
          </option>
          {categories.map((category: Category) => (
            <option key={category.id} value={category.id}>
              {t(category.name)}
            </option>
          ))}
        </select>
      </Field>
      <Field
        name="photos"
        label={article ? t("Nouvelles photos (1 à {0}), sinon les actuelles sont gardées", MAX_PHOTOS) : t("Photos (1 à {0})", MAX_PHOTOS)}
        error={errorOf("photos")}
        count={[photos.length, MAX_PHOTOS, "{0} / {1} photos"]}
      >
        <input
          {...fieldProps("photos", "count")}
          type="file"
          accept="image/jpeg,image/png,image/webp"
          multiple
          onChange={(e) => {
            setPhotos(Array.from(e.target.files ?? []));
            check("photos");
          }}
        />
      </Field>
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
      {attempted && invalid.length > 0 && <p role="alert" className="alert sm:col-span-2">{t("Corrigez les champs signalés en rouge.")}</p>}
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
