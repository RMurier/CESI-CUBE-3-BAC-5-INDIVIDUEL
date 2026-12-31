import { apiConfig } from "../config";
import type { OrderStatus } from "./orders";

export interface WalletSale {
  orderId: string;
  articleTitle: string;
  amount: number;
  paidAt: string;
  status: OrderStatus;
}

export type WalletPayoutState = "InProgress" | "Paid" | "Failed";

export interface WalletPayout {
  id: string;
  amount: number;
  state: WalletPayoutState;
  createdAt: string;
  expectedAt: string;
}

export interface Wallet {
  /** Montant virable maintenant vers le RIB. */
  available: number;
  /** Versé, disponible sous quelques jours. */
  pending: number;
  /** Ventes payées, gardées jusqu'à ce que l'acheteur confirme la réception. */
  awaitingReception: number;
  /** Total net gagné depuis le début, hors frais de port, commission déduite. */
  totalEarned: number;
  sales: WalletSale[];
  payouts: WalletPayout[];
}

async function send<T>(token: string, path: string, method: string, fallback: string): Promise<T> {
  const res: Response = await fetch(`${apiConfig.catalog}/seller/wallet${path}`, {
    method,
    cache: "no-store",
    headers: { Authorization: `Bearer ${token}` },
  });
  if (!res.ok) {
    const body: { message?: string } | null = await res.json().catch(() => null);
    throw new Error(body?.message ?? fallback);
  }
  return (await res.json()) as T;
}

export function getWallet(token: string): Promise<Wallet> {
  return send<Wallet>(token, "", "GET", "Impossible de charger votre portefeuille.");
}

/** Vire tout le solde disponible vers le RIB du vendeur. */
export function requestPayout(token: string): Promise<{ amount: number }> {
  return send<{ amount: number }>(token, "/payouts", "POST", "Le virement n'a pas pu être lancé.");
}
