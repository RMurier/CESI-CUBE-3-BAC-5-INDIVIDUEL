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
    <div className="flex flex-col gap-6">
      <h1 className="text-3xl font-semibold tracking-tight">Messages</h1>
      {error && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          {error}
        </p>
      )}
      {!conversations && !error && <p className="text-sm text-zinc-500">Chargement…</p>}
      {conversations?.length === 0 && (
        <p className="text-sm text-zinc-600 dark:text-zinc-400">
          Aucun message pour l&apos;instant. Ouvrez un article pour écrire à son vendeur.
        </p>
      )}
      {conversations && conversations.length > 0 && (
        <ul className="flex flex-col gap-2">
          {conversations.map((conversation: ConversationSummary) => (
            <li key={conversation.id}>
              <Link
                href={`/messages/${conversation.id}`}
                className="flex items-center justify-between gap-4 rounded-lg border border-black/[.08] px-4 py-3 hover:border-black/[.2] dark:border-white/[.145] dark:hover:border-white/[.3]"
              >
                <span className="min-w-0">
                  <span className="block font-medium">{conversation.otherName}</span>
                  <span className="block text-sm text-zinc-600 dark:text-zinc-400">{conversation.articleTitle}</span>
                  <span className={`block truncate text-sm ${conversation.unreadCount > 0 ? "font-semibold" : ""}`}>
                    {conversation.lastMessage}
                  </span>
                </span>
                <span className="flex shrink-0 flex-col items-end gap-1 text-xs text-zinc-600 dark:text-zinc-400">
                  {dateFormat.format(new Date(conversation.lastMessageAt))}
                  {conversation.unreadCount > 0 && (
                    <span className="rounded-full bg-foreground px-2 py-0.5 text-background">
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
