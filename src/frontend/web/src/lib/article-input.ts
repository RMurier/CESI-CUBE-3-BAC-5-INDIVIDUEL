import { MAX_PHOTOS } from "@/lib/photo";

/** Mêmes limites que Catalog (ArticleInput.cs), qui les vérifie aussi. */
export const MAX_TITLE: number = 200;
export const MIN_DESCRIPTION: number = 10;
export const MAX_DESCRIPTION: number = 4000;
export const MAX_PRICE: number = 50_000;
/** Photo d'origine : elle est réduite avant l'envoi, mais un fichier énorme bloquerait le navigateur. */
const MAX_PHOTO_MB: number = 20;
const PHOTO_TYPES: readonly string[] = ["image/jpeg", "image/png", "image/webp"];

export interface ArticleDraft {
  title: string;
  description: string;
  price: string;
  parcelSize: string;
  categoryId: string;
  photos: File[];
}

export type ArticleField = keyof ArticleDraft;

/** Texte à traduire, avec ses valeurs. */
export type FieldError = readonly [text: string, ...values: (string | number)[]];

function titleError(title: string): FieldError | null {
  if (title.trim() === "") return ["Indiquez un titre."];
  return title.trim().length > MAX_TITLE ? ["Titre trop long : {0} caractères au maximum.", MAX_TITLE] : null;
}

function descriptionError(description: string): FieldError | null {
  const length: number = description.trim().length;
  if (length === 0) return ["Écrivez une description."];
  if (length < MIN_DESCRIPTION) return ["Description trop courte : {0} caractères au minimum.", MIN_DESCRIPTION];
  return length > MAX_DESCRIPTION ? ["Description trop longue : {0} caractères au maximum.", MAX_DESCRIPTION] : null;
}

function priceError(price: string): FieldError | null {
  // Vide aussi quand le navigateur ne sait pas lire le nombre.
  if (price.trim() === "") return ["Indiquez un prix, en chiffres."];
  const valid: boolean = /^\d+(\.\d{1,2})?$/.test(price) && Number(price) > 0 && Number(price) <= MAX_PRICE;
  return valid ? null : ["Indiquez un prix entre 0,01 € et 50 000 €."];
}

function photosError(photos: File[], required: boolean): FieldError | null {
  if (photos.length === 0) return required ? ["Ajoutez au moins une photo."] : null;
  if (photos.length > MAX_PHOTOS) return ["{0} photos au maximum.", MAX_PHOTOS];
  const wrongType: File | undefined = photos.find((photo: File) => !PHOTO_TYPES.includes(photo.type));
  if (wrongType) return ["« {0} » n'est pas une photo JPEG, PNG ou WebP.", wrongType.name];
  const tooBig: File | undefined = photos.find((photo: File) => photo.size > MAX_PHOTO_MB * 1024 * 1024);
  return tooBig ? ["« {0} » dépasse {1} Mo.", tooBig.name, MAX_PHOTO_MB] : null;
}

/** Une erreur au plus par champ ; un champ valide n'y figure pas. Dans l'ordre d'affichage. */
export function articleErrors(draft: ArticleDraft, photosRequired: boolean): Partial<Record<ArticleField, FieldError>> {
  const all: Record<ArticleField, FieldError | null> = {
    title: titleError(draft.title),
    description: descriptionError(draft.description),
    price: priceError(draft.price),
    parcelSize: draft.parcelSize === "" ? ["Choisissez une taille de colis."] : null,
    categoryId: draft.categoryId === "" ? ["Choisissez une catégorie."] : null,
    photos: photosError(draft.photos, photosRequired),
  };
  return Object.fromEntries(Object.entries(all).filter(([, error]: [string, FieldError | null]) => error !== null));
}
