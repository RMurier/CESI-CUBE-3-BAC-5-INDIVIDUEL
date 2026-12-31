import { apiConfig } from "../config";

/** System.Text.Json sérialise les enums en entier par défaut (pas de JsonStringEnumConverter côté API). */
export const ArticleStatus = {
  PendingReview: 0,
  Published: 1,
  Rejected: 2,
  Sold: 3,
  Removed: 4,
} as const;

export type ArticleStatusCode = (typeof ArticleStatus)[keyof typeof ArticleStatus];

export interface ArticlePhoto {
  id: string;
}

export interface Article {
  id: string;
  shopId: string;
  title: string;
  description: string;
  price: number;
  shippingCost: number;
  categoryId: string | null;
  status: ArticleStatusCode;
  rejectionReason: string | null;
  submittedAt: string;
  publishedAt: string | null;
  /** Dans l'ordre d'envoi ; vide pour les articles antérieurs aux photos. */
  photos: ArticlePhoto[];
}

export interface Category {
  id: string;
  name: string;
  createdAt: string;
}

export interface ParcelSize {
  code: string;
  name: string;
  description: string;
  shippingCost: number;
}

export interface ShopSummary {
  id: string;
  sellerId: string;
  name: string;
  description: string | null;
  createdAt: string;
}

export interface MyShop {
  id: string;
  name: string;
  articleCount: number;
}

export function articleStatusLabel(status: ArticleStatusCode): string {
  switch (status) {
    case ArticleStatus.Published:
      return "En ligne";
    case ArticleStatus.Rejected:
      return "Rejeté";
    case ArticleStatus.Sold:
      return "Vendu";
    case ArticleStatus.Removed:
      return "Retiré";
    default:
      return "En cours de contrôle";
  }
}

async function parseOrThrow<T>(res: Response, fallback: string): Promise<T> {
  if (!res.ok) {
    const body = await res.json().catch(() => null);
    throw new Error(body?.message ?? fallback);
  }
  return (await res.json()) as T;
}

export interface ArticleFilters {
  categoryId?: string;
  q?: string;
  minPrice?: string;
  maxPrice?: string;
}

/** Les filtres vides sont ignorés, les autres se cumulent. */
export function listPublishedArticles(filters: ArticleFilters = {}): Promise<Article[]> {
  const params: URLSearchParams = new URLSearchParams(
    Object.entries(filters).filter((entry: [string, string | undefined]): entry is [string, string] => !!entry[1]?.trim()),
  );
  const encoded: string = params.toString();
  const query: string = encoded ? `?${encoded}` : "";
  return fetch(`${apiConfig.catalog}/articles${query}`, { cache: "no-store" }).then((res) =>
    parseOrThrow(res, "Impossible de charger le catalogue."),
  );
}

export function listCategories(): Promise<Category[]> {
  return fetch(`${apiConfig.catalog}/categories`, { cache: "no-store" }).then((res) =>
    parseOrThrow(res, "Impossible de charger les catégories."),
  );
}

/** Tarifs de port par taille de colis, fixés par le serveur. */
export function listParcelSizes(): Promise<ParcelSize[]> {
  return fetch(`${apiConfig.catalog}/parcel-sizes`, { cache: "no-store" }).then((res) =>
    parseOrThrow(res, "Impossible de charger les tailles de colis."),
  );
}

/** Part gardée par Collector, sur l'article et le port (0,05 pour 5 %). */
export async function getCommissionRate(): Promise<number> {
  const res: Response = await fetch(`${apiConfig.catalog}/commission-rate`, { cache: "no-store" });
  return (await parseOrThrow<{ rate: number }>(res, "Impossible de charger la commission.")).rate;
}

export function createCategory(token: string, name: string): Promise<Category> {
  return fetch(`${apiConfig.catalog}/categories`, {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
    body: JSON.stringify({ name }),
  }).then((res) => parseOrThrow(res, "Impossible de créer la catégorie."));
}

export function getArticle(id: string): Promise<Article> {
  return fetch(`${apiConfig.catalog}/articles/${id}`, { cache: "no-store" }).then((res) =>
    parseOrThrow(res, "Article introuvable."),
  );
}

export function articlePhotoUrl(articleId: string, photoId: string): string {
  return `${apiConfig.catalog}/articles/${articleId}/photos/${photoId}`;
}

export function listMyShops(token: string): Promise<MyShop[]> {
  return fetch(`${apiConfig.catalog}/shops/mine`, { cache: "no-store", headers: { Authorization: `Bearer ${token}` } }).then((res: Response) =>
    parseOrThrow(res, "Impossible de charger vos boutiques."),
  );
}

export function createShop(token: string, name: string, description: string): Promise<ShopSummary> {
  return fetch(`${apiConfig.catalog}/shops`, {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
    body: JSON.stringify({ name, description: description || null }),
  }).then((res) => parseOrThrow(res, "Impossible de créer la boutique."));
}

export interface CreateArticleInput {
  title: string;
  description: string;
  price: number;
  /** Code d'une ParcelSize : c'est elle qui fixe les frais de port. */
  parcelSize: string;
  categoryId: string;
  /** Images en base64, voir preparePhoto. */
  photos: string[];
}

/** Met un article en vente au nom de l'utilisateur connecté. */
export function publishArticle(token: string, input: CreateArticleInput): Promise<Article> {
  return fetch(`${apiConfig.catalog}/articles`, {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
    body: JSON.stringify(input),
  }).then((res: Response) => parseOrThrow<Article>(res, "Impossible de soumettre l'article."));
}

export function listMyArticles(token: string): Promise<Article[]> {
  return fetch(`${apiConfig.catalog}/articles/mine`, { cache: "no-store", headers: { Authorization: `Bearer ${token}` } }).then((res: Response) =>
    parseOrThrow<Article[]>(res, "Impossible de charger vos articles."),
  );
}

/** Moyenne des notes reçues, null sans aucune note. */
export interface Reputation {
  average: number | null;
  count: number;
}

export interface Seller {
  sellerId: string;
  shopName: string;
  reputation: Reputation;
}

/** Nom public et note du vendeur. */
export async function getSeller(articleId: string): Promise<Seller> {
  const res: Response = await fetch(`${apiConfig.catalog}/articles/${articleId}/seller`, { cache: "no-store" });
  return parseOrThrow<Seller>(res, "Vendeur inconnu.");
}

/** Données de démonstration seulement : le site ne montre pas de boutique. */
export function createArticle(token: string, shopId: string, input: CreateArticleInput): Promise<Article> {
  return fetch(`${apiConfig.catalog}/shops/${shopId}/articles`, {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
    body: JSON.stringify(input),
  }).then((res) => parseOrThrow(res, "Impossible de soumettre l'article."));
}

export interface SellerReview {
  rating: number;
  /** Article vendu, null quand la note a été reçue pour un achat. */
  articleTitle: string | null;
  createdAt: string;
}

export interface SellerProfile {
  id: string;
  name: string;
  sellerSince: string;
  soldCount: number;
  reputation: Reputation;
  reviews: SellerReview[];
  articles: Article[];
}

/** Page publique d'un vendeur. */
export async function getSellerProfile(sellerId: string): Promise<SellerProfile> {
  const res: Response = await fetch(`${apiConfig.catalog}/sellers/${encodeURIComponent(sellerId)}`, { cache: "no-store" });
  return parseOrThrow<SellerProfile>(res, "Ce vendeur n'existe pas ou n'a plus de compte.");
}
