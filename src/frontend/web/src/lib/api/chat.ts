import { apiConfig } from "../config";

export type OrderStep = "Paid" | "Shipped" | "Received";

export interface ConversationSummary {
  id: string;
  articleTitle: string;
  /** Vendeur vu par l'acheteur, nom de l'acheteur vu par le vendeur. */
  otherName: string;
  lastMessage: string;
  lastMessageAt: string;
  unreadCount: number;
  /** Étape de la commande, null sans achat. */
  orderStep: OrderStep | null;
}

export interface ChatMessage {
  id: string;
  conversationId: string;
  senderId: string;
  content: string;
  sentAt: string;
  isDeleted: boolean;
  /** Renseigné quand la ligne annonce une étape de la commande ou une offre de prix, au lieu d'un message écrit. */
  orderStep: OrderStep | "Offer" | null;
}

export interface Conversation {
  id: string;
  articleId: string;
  articleTitle: string;
  otherName: string;
  buyerId: string;
  sellerId: string;
  orderId: string | null;
  orderStep: OrderStep | null;
  messages: ChatMessage[];
}

async function send(token: string, path: string, init: RequestInit, fallback: string): Promise<Response> {
  const res: Response = await fetch(`${apiConfig.chat}/conversations${path}`, {
    ...init,
    cache: "no-store",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
  });
  if (!res.ok) {
    const body: { message?: string } | null = await res.json().catch(() => null);
    throw new Error(body?.message ?? fallback);
  }
  return res;
}

/** Retrouve ou crée la conversation avec le vendeur de l'article, et renvoie son identifiant. */
export async function openConversation(token: string, articleId: string): Promise<string> {
  const init: RequestInit = { method: "POST", body: JSON.stringify({ articleId }) };
  const res: Response = await send(token, "", init, "Impossible de contacter le vendeur.");
  return ((await res.json()) as { id: string }).id;
}

export async function listConversations(token: string): Promise<ConversationSummary[]> {
  return (await send(token, "", {}, "Impossible de charger vos messages.")).json();
}

export async function getConversation(token: string, id: string): Promise<Conversation> {
  return (await send(token, `/${encodeURIComponent(id)}`, {}, "Conversation introuvable.")).json();
}

export async function sendMessage(token: string, id: string, content: string): Promise<ChatMessage> {
  const init: RequestInit = { method: "POST", body: JSON.stringify({ content }) };
  return (await send(token, `/${encodeURIComponent(id)}/messages`, init, "Votre message n'a pas été envoyé.")).json();
}

export async function markConversationRead(token: string, id: string, lastMessageId: string): Promise<void> {
  const init: RequestInit = { method: "POST", body: JSON.stringify({ lastMessageId }) };
  await send(token, `/${encodeURIComponent(id)}/read`, init, "Lecture non enregistrée.");
}

export async function getUnreadCount(token: string): Promise<number> {
  const res: Response = await send(token, "/unread-count", {}, "Messages non lus indisponibles.");
  return ((await res.json()) as { count: number }).count;
}
