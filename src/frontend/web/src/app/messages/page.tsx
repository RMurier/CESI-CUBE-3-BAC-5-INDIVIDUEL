"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { listConversations, type ConversationSummary } from "@/lib/api/chat";
import { useAuth } from "@/lib/auth-context";
import { useChatUpdates } from "@/lib/use-chat-updates";

const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat("fr-FR", { dateStyle: "short", timeStyle: "short" });

export default function MessagesPage() {
  const { auth, loading }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [conversations, setConversations] = useState<ConversationSummary[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  useChatUpdates(
    useCallback(async (token: string): Promise<void> => {
      try {
        setConversations(await listConversations(token));
        setError(null);
      } catch (err) {
        setError(err instanceof Error ? err.message : "Impossible de charger vos messages.");
      }
    }, []),
  );

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <h1 className="title">Messages</h1>
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
      {!conversations && !error && <p className="text-sm text-muted">Chargement…</p>}
      {conversations?.length === 0 && (
        <p className="text-sm text-muted">
          Aucun message pour l&apos;instant. Ouvrez un article pour écrire à son vendeur.
        </p>
      )}
      {conversations && conversations.length > 0 && (
        <ul className="flex flex-col gap-2">
          {conversations.map((conversation: ConversationSummary) => (
            <li key={conversation.id}>
              <Link
                href={`/messages/${conversation.id}`}
                className="row flex items-center gap-4"
              >
                <span aria-hidden="true" className="flex size-12 shrink-0 items-center justify-center rounded-full bg-sun text-lg font-extrabold text-ink">
                  {conversation.otherName.charAt(0).toUpperCase()}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block font-medium">{conversation.otherName}</span>
                  <span className="block text-sm text-muted">{conversation.articleTitle}</span>
                  <span className={`block truncate text-sm ${conversation.unreadCount > 0 ? "font-semibold" : ""}`}>
                    {conversation.lastMessage}
                  </span>
                </span>
                <span className="flex shrink-0 flex-col items-end gap-1 text-xs text-muted">
                  {dateFormat.format(new Date(conversation.lastMessageAt))}
                  {conversation.unreadCount > 0 && (
                    <span className="rounded-full bg-brand px-2 py-0.5 font-bold text-on-brand">
                      {conversation.unreadCount}
                      <span className="sr-only"> {conversation.unreadCount > 1 ? "non lus" : "non lu"}</span>
                    </span>
                  )}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
