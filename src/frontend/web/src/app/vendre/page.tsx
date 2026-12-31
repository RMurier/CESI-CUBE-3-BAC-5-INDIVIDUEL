"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { BecomeSeller } from "@/components/BecomeSeller";
import { listCategories, listParcelSizes, publishArticle, type Category, type ParcelSize } from "@/lib/api/catalog";
import { useAuth } from "@/lib/auth-context";
import { MAX_PHOTOS, preparePhoto } from "@/lib/photo";
import { commission, sellerGain, useCommissionRate } from "@/lib/seller-gain";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

function ArticleForm() {
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [categories, setCategories] = useState<Category[]>([]);
  const [parcelSizes, setParcelSizes] = useState<ParcelSize[]>([]);
  const [title, setTitle] = useState<string>("");
  const [description, setDescription] = useState<string>("");
  const [price, setPrice] = useState<string>("");
  const [parcelSize, setParcelSize] = useState<string>("");
  const [categoryId, setCategoryId] = useState<string>("");
  const [photos, setPhotos] = useState<File[]>([]);
  const [submitting, setSubmitting] = useState<boolean>(false);
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    listCategories()
      .then(setCategories)
      .catch((err: Error) => setFormError(`${err.message} Rechargez la page.`));
    listParcelSizes()
      .then(setParcelSizes)
      .catch((err: Error) => setFormError(`${err.message} Rechargez la page.`));
  }, []);

  const commissionRate: number | null = useCommissionRate();
  const selectedSize: ParcelSize | undefined = parcelSizes.find((size: ParcelSize) => size.code === parcelSize);
  const gain: number | null =
    commissionRate !== null && selectedSize && Number(price) > 0
      ? sellerGain(Number(price), selectedSize.shippingCost, commissionRate)
      : null;

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setFormError(null);
    if (photos.length > MAX_PHOTOS) {
      setFormError(`${MAX_PHOTOS} photos au maximum.`);
      return;
    }
    setSubmitting(true);
    try {
      await publishArticle(await getToken(), {
        title,
        description,
        price: Number(price),
        parcelSize,
        categoryId,
        photos: await Promise.all(photos.map(preparePhoto)),
      });
      router.push("/mes-articles");
    } catch (err) {
      setFormError(err instanceof Error ? err.message : "Impossible de soumettre l'article.");
      setSubmitting(false);
    }
  }

  return (
    <form onSubmit={handleSubmit} className="panel grid grid-cols-1 gap-3 sm:grid-cols-2">
      <label className="label sm:col-span-2">
        Titre{" "}
        <input
          required
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          className="field"
        />
      </label>
      <label className="label sm:col-span-2">
        Description{" "}
        <textarea
          required
          minLength={10}
          value={description}
          onChange={(e) => setDescription(e.target.value)}
          className="field"
        />
      </label>
      <label className="label">
        Prix (€){" "}
        <input
          type="number"
          min="0.01"
          step="0.01"
          required
          value={price}
          onChange={(e) => setPrice(e.target.value)}
          className="field"
        />
      </label>
      <div className="label sm:col-span-2">
        <label htmlFor="parcel-size">Taille du colis</label>
        <select
          id="parcel-size"
          aria-describedby="parcel-size-help"
          required
          value={parcelSize}
          onChange={(e) => setParcelSize(e.target.value)}
          className="field"
        >
          <option value="" disabled>
            Choisir une taille
          </option>
          {parcelSizes.map((size: ParcelSize) => (
            <option key={size.code} value={size.code}>
              {size.name}, {size.description} ({currency.format(size.shippingCost)})
            </option>
          ))}
        </select>
        <p id="parcel-size-help" className="text-xs text-muted">
          Colis emballé. Si les dimensions ou le poids dépassent, prenez la taille au-dessus. Les frais de port, payés
          par l&apos;acheteur, en découlent.
        </p>
      </div>
      <label className="label sm:col-span-2">
        Catégorie{" "}
        <select
          required
          value={categoryId}
          onChange={(e) => setCategoryId(e.target.value)}
          className="field"
        >
          <option value="" disabled>
            Choisir une catégorie
          </option>
          {categories.map((category: Category) => (
            <option key={category.id} value={category.id}>
              {category.name}
            </option>
          ))}
        </select>
      </label>
      <label className="label sm:col-span-2">
        Photos (1 à {MAX_PHOTOS}){" "}
        <input
          type="file"
          accept="image/jpeg,image/png,image/webp"
          multiple
          required
          onChange={(e) => setPhotos(Array.from(e.target.files ?? []))}
          className="field"
        />
      </label>
      <div role="status" className="rounded-lg border border-line bg-background p-4 text-sm sm:col-span-2">
        {gain === null || commissionRate === null || !selectedSize ? (
          <p>Indiquez le prix et la taille du colis pour voir combien vous gagnez.</p>
        ) : (
          <>
            <p className="text-xl font-semibold">Vous gagnez {currency.format(gain)}</p>
            <p>
              {currency.format(Number(price))} moins {currency.format(commission(Number(price), selectedSize.shippingCost, commissionRate))} de commission (
              {(commissionRate * 100).toLocaleString("fr-FR")} % sur l&apos;article et le port). L&apos;acheteur paie le port en
              plus.
            </p>
          </>
        )}
      </div>
      {formError && <p role="alert" className="alert sm:col-span-2">{formError}</p>}
      <button
        type="submit"
        disabled={submitting}
        className="btn sm:col-span-2"
      >
        {submitting ? "Soumission…" : "Soumettre l'article"}
      </button>
    </form>
  );
}

export default function SellPage() {
  const { auth, loading }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  if (loading || !auth) return <p className="text-sm text-muted">Chargement…</p>;
  const isSeller: boolean = auth.roles.includes("Seller");

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="title">Vendre un article</h1>
        {isSeller && (
          <Link href="/mes-articles" className="link text-sm">
            Voir mes articles
          </Link>
        )}
      </div>
      {isSeller ? <ArticleForm /> : <BecomeSeller />}
    </div>
  );
}
