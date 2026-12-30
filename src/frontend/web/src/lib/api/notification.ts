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
