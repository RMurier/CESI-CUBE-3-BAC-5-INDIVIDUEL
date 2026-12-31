import { apiConfig } from "../config";

export type OrderStatus = "Pending" | "Paid" | "Cancelled";

export interface Order {
  id: string;
  articleId: string;
  articleTitle: string;
  itemPrice: number;
  shippingCost: number;
  totalAmount: number;
  commissionAmount: number;
  status: OrderStatus;
  createdAt: string;
  paidAt: string | null;
}

export const orderStatusLabel: Record<OrderStatus, string> = {
  Pending: "Paiement en attente",
  Paid: "Payée",
  Cancelled: "Annulée",
};

async function parseOrThrow<T>(res: Response, fallback: string): Promise<T> {
  if (!res.ok) {
    const body = await res.json().catch(() => null);
    throw new Error(body?.message ?? fallback);
  }
  return (await res.json()) as T;
}

const authHeaders = (token: string) => ({ Authorization: `Bearer ${token}` });

/** Réserve l'article ; le paiement se fait ensuite sur la page de la commande. */
export function createOrder(token: string, articleId: string): Promise<{ orderId: string }> {
  return fetch(`${apiConfig.catalog}/orders`, {
    method: "POST",
    headers: { "Content-Type": "application/json", ...authHeaders(token) },
    body: JSON.stringify({ articleId }),
  }).then((res) => parseOrThrow(res, "Impossible de lancer le paiement."));
}

export function getOrder(token: string, id: string): Promise<Order> {
  return fetch(`${apiConfig.catalog}/orders/${id}`, { headers: authHeaders(token), cache: "no-store" }).then((res) =>
    parseOrThrow(res, "Commande introuvable."),
  );
}

export interface OrderPayment {
  publishableKey: string;
  /** Absent quand la session de paiement n'est plus ouverte. */
  clientSecret: string | null;
  paid: boolean;
}

/** De quoi afficher les champs carte, ou null si l'utilisateur n'est pas l'acheteur (le vendeur voit aussi la commande). */
export async function getOrderPayment(token: string, id: string): Promise<OrderPayment | null> {
  const res: Response = await fetch(`${apiConfig.catalog}/orders/${id}/payment`, { headers: authHeaders(token), cache: "no-store" });
  if (res.status === 404) return null;
  return parseOrThrow<OrderPayment>(res, "Impossible d'afficher le paiement.");
}

export function listMyOrders(token: string): Promise<Order[]> {
  return fetch(`${apiConfig.catalog}/orders/mine`, { headers: authHeaders(token), cache: "no-store" }).then((res) =>
    parseOrThrow(res, "Impossible de charger vos commandes."),
  );
}

export type PayoutState = "None" | "Incomplete" | "DocumentRequired" | "AddressProofRequired" | "Verifying" | "Ready";

export interface PayoutStatus {
  state: PayoutState;
  /** Clé publique Stripe, propre à l'environnement : sert à créer les jetons dans le navigateur. */
  publishableKey: string;
}

export function getPayoutStatus(token: string): Promise<PayoutStatus> {
  return fetch(`${apiConfig.catalog}/seller/payout-account`, { headers: authHeaders(token), cache: "no-store" }).then((res) =>
    parseOrThrow(res, "Impossible de lire l'état de vos paiements."),
  );
}

export interface PayoutTokens {
  accountToken?: string;
  bankAccountToken?: string;
}

/** N'envoie que des jetons : ni identité, ni IBAN. */
export function savePayoutAccount(token: string, tokens: PayoutTokens): Promise<PayoutStatus> {
  return fetch(`${apiConfig.catalog}/seller/payout-account`, {
    method: "PUT",
    headers: { "Content-Type": "application/json", ...authHeaders(token) },
    body: JSON.stringify(tokens),
  }).then((res) => parseOrThrow(res, "Impossible d'enregistrer vos informations de paiement."));
}
