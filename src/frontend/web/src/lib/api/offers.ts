import { apiConfig } from "../config";

export type OfferStatus = "Pending" | "Accepted" | "Refused" | "Replaced";

export interface Offer {
  id: string;
  amount: number;
  status: OfferStatus;
  /** Proposée par la personne connectée : c'est à l'autre de répondre. */
  mine: boolean;
  createdAt: string;
}

async function send<T>(token: string, path: string, init: RequestInit, fallback: string): Promise<T> {
  const res: Response = await fetch(`${apiConfig.catalog}${path}`, {
    ...init,
    cache: "no-store",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
  });
  if (!res.ok) {
    const body: { message?: string } | null = await res.json().catch(() => null);
    throw new Error(body?.message ?? fallback);
  }
  return (await res.json()) as T;
}

/** Dernière offre de cet acheteur sur l'article, null s'il n'y en a pas. */
export async function getLatestOffer(token: string, articleId: string, buyerId: string): Promise<Offer | null> {
  const path: string = `/articles/${articleId}/offer?buyerId=${encodeURIComponent(buyerId)}`;
  return (await send<{ offer: Offer | null }>(token, path, {}, "Impossible de charger l'offre.")).offer;
}

export function makeOffer(token: string, articleId: string, buyerId: string, amount: number): Promise<Offer> {
  const init: RequestInit = { method: "POST", body: JSON.stringify({ amount, buyerId }) };
  return send<Offer>(token, `/articles/${articleId}/offers`, init, "Votre offre n'a pas été envoyée. Réessayez.");
}

export function answerOffer(token: string, offerId: string, answer: "accept" | "refuse"): Promise<Offer> {
  return send<Offer>(token, `/offers/${offerId}/${answer}`, { method: "POST" }, "Votre réponse n'a pas été enregistrée. Réessayez.");
}
