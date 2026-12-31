import { apiConfig } from "../config";

export interface UserNotification {
  id: string;
  userId: string;
  message: string;
  read: boolean;
  createdAt: string;
}

export async function subscribe(token: string, keyword: string): Promise<void> {
  const res: Response = await fetch(`${apiConfig.notification}/subscriptions`, {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
    body: JSON.stringify({ keyword }),
  });
  if (!res.ok) throw new Error("Impossible de créer l'abonnement.");
}

export interface Subscription {
  id: string;
  keyword: string;
}

export async function listSubscriptions(token: string): Promise<Subscription[]> {
  const res: Response = await fetch(`${apiConfig.notification}/subscriptions`, {
    cache: "no-store",
    headers: { Authorization: `Bearer ${token}` },
  });
  if (!res.ok) throw new Error("Impossible de charger vos centres d'intérêt.");
  return res.json();
}

export async function unsubscribe(token: string, id: string): Promise<void> {
  const res: Response = await fetch(`${apiConfig.notification}/subscriptions/${id}`, {
    method: "DELETE",
    headers: { Authorization: `Bearer ${token}` },
  });
  if (!res.ok && res.status !== 404) throw new Error("Impossible de supprimer ce centre d'intérêt.");
}

export async function listNotifications(token: string, userId: string): Promise<UserNotification[]> {
  const res: Response = await fetch(`${apiConfig.notification}/notifications/${userId}`, {
    cache: "no-store",
    headers: { Authorization: `Bearer ${token}` },
  });
  if (!res.ok) throw new Error("Impossible de charger les notifications.");
  return res.json();
}

export async function markRead(token: string, id: string): Promise<void> {
  const res: Response = await fetch(`${apiConfig.notification}/notifications/${id}/read`, {
    method: "POST",
    headers: { Authorization: `Bearer ${token}` },
  });
  if (!res.ok) throw new Error("Impossible de marquer la notification comme lue.");
}
