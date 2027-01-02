import { apiConfig } from "../config";

/** Back-office : appels réservés au rôle Admin (Identity, Catalog, Chat). */

export interface AdminUser {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  isEmailConfirmed: boolean;
  isSuspended: boolean;
  suspendedAt: string | null;
  createdAt: string;
}

/** Statut renvoyé en texte par GET /admin/articles (contrairement aux endpoints publics). */
export type AdminArticleStatus = "PendingReview" | "Published" | "Rejected" | "Sold" | "Removed";

export interface AdminArticle {
  id: string;
  shopId: string;
  shopName: string;
  sellerId: string;
  title: string;
  price: number;
  status: AdminArticleStatus;
  rejectionReason: string | null;
  submittedAt: string;
  description: string;
  /** Rempli quand le contrôle automatique doute : un administrateur doit décider. */
  reviewReason: string | null;
  photoIds: string[];
}

export interface AdminChatMessage {
  id: string;
  conversationId: string;
  senderId: string;
  content: string;
  sentAt: string;
  deletedAt: string | null;
}

async function send<T>(url: string, token: string, init: RequestInit, fallback: string): Promise<T> {
  const res: Response = await fetch(url, {
    ...init,
    cache: "no-store",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}`, ...init.headers },
  });
  if (!res.ok) {
    const body: { message?: string } | null = await res.json().catch(() => null);
    throw new Error(body?.message ?? fallback);
  }
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export function listUsers(token: string): Promise<AdminUser[]> {
  return send<AdminUser[]>(`${apiConfig.identity}/admin/users`, token, {}, "Impossible de charger les utilisateurs.");
}

export function suspendUser(token: string, userId: string): Promise<AdminUser> {
  return send<AdminUser>(`${apiConfig.identity}/admin/users/${userId}/suspend`, token, { method: "POST" }, "Suspension impossible.");
}

export function reactivateUser(token: string, userId: string): Promise<AdminUser> {
  return send<AdminUser>(`${apiConfig.identity}/admin/users/${userId}/reactivate`, token, { method: "POST" }, "Réactivation impossible.");
}

export function listAdminArticles(token: string, status?: AdminArticleStatus): Promise<AdminArticle[]> {
  const query: string = status ? `?status=${status}` : "";
  return send<AdminArticle[]>(`${apiConfig.catalog}/admin/articles${query}`, token, {}, "Impossible de charger les articles.");
}

export function listArticlesToReview(token: string): Promise<AdminArticle[]> {
  return send<AdminArticle[]>(`${apiConfig.catalog}/admin/articles?toReview=true`, token, {}, "Impossible de charger les articles.");
}

export function decideArticle(token: string, articleId: string, decision: "approve" | "reject"): Promise<void> {
  return send<void>(`${apiConfig.catalog}/admin/articles/${articleId}/${decision}`, token, { method: "POST" }, "Décision impossible.");
}

/** Photo d'un article, même pas encore en ligne : l'accès demande le jeton, une simple adresse d'image ne suffit pas. */
export async function loadArticlePhoto(token: string, articleId: string, photoId: string): Promise<Blob> {
  const res: Response = await fetch(`${apiConfig.catalog}/admin/articles/${articleId}/photos/${photoId}`, {
    cache: "no-store",
    headers: { Authorization: `Bearer ${token}` },
  });
  if (!res.ok) throw new Error("Impossible de charger la photo.");
  return res.blob();
}

export function removeArticle(token: string, articleId: string): Promise<void> {
  return send<void>(`${apiConfig.catalog}/admin/articles/${articleId}/remove`, token, { method: "POST" }, "Retrait impossible.");
}

export function deleteCategory(token: string, categoryId: string): Promise<void> {
  return send<void>(`${apiConfig.catalog}/categories/${categoryId}`, token, { method: "DELETE" }, "Suppression impossible.");
}

export function listRecentMessages(token: string): Promise<AdminChatMessage[]> {
  return send<AdminChatMessage[]>(`${apiConfig.chat}/admin/messages?take=100`, token, {}, "Impossible de charger les messages.");
}

export function deleteMessage(token: string, messageId: string): Promise<void> {
  return send<void>(`${apiConfig.chat}/admin/messages/${messageId}`, token, { method: "DELETE" }, "Suppression impossible.");
}

/** Efface tout sauf les comptes admin. Le serveur refuse hors de l'environnement de dev. */
export function resetAllData(token: string, confirmation: string): Promise<{ deletedUsers: number }> {
  const init: RequestInit = { method: "POST", body: JSON.stringify({ confirmation }) };
  return send<{ deletedUsers: number }>(`${apiConfig.identity}/admin/reset`, token, init, "Les données n'ont pas été effacées.");
}

export async function isDataResetEnabled(): Promise<boolean> {
  const res: Response = await fetch("/api/demo", { cache: "no-store" });
  return res.ok && ((await res.json()) as { resetEnabled: boolean }).resetEnabled;
}
