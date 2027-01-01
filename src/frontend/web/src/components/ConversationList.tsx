"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useCallback, useState } from "react";
import { listConversations, type ConversationSummary, type OrderStep } from "@/lib/api/chat";
import { useChatUpdates } from "@/lib/use-chat-updates";
import { useI18n, type I18n } from "@/lib/i18n";
import { translateMessage, translateName } from "@/lib/i18n/translate";

const DATE_FORMAT: Intl.DateTimeFormatOptions = { day: "numeric", month: "short" };

const STEP_LABEL: Record<OrderStep, string> = { Paid: "Payé", Shipped: "En route", Received: "Reçu" };

export function ConversationList() {
  const { t, locale }: I18n = useI18n();
  const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, DATE_FORMAT);
  const pathname: string | null = usePathname();
  const [conversations, setConversations] = useState<ConversationSummary[] | null>(null);
  const [error, setError] = useState<string | null>(null);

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

  if (error) {
    return (
      <p role="alert" className="alert">
        {t(error)}
      </p>
    );
  }
  if (!conversations) return <p className="text-sm text-muted">{t("Chargement…")}</p>;
  if (conversations.length === 0) {
    return <p className="text-sm text-muted">{t("Aucun message pour l'instant. Ouvrez un article pour écrire à son vendeur.")}</p>;
  }

  return (
    <ul className="flex flex-col gap-1">
      {conversations.map((conversation: ConversationSummary) => {
        const active: boolean = pathname === `/messages/${conversation.id}`;
        return (
          <li key={conversation.id}>
            <Link
              href={`/messages/${conversation.id}`}
              aria-current={active ? "page" : undefined}
              className={`flex flex-col gap-0.5 rounded-xl px-3 py-3 ${active ? "bg-surface" : "hover:bg-surface"}`}
            >
              <span className="flex items-baseline justify-between gap-3">
                <span className="truncate font-semibold">{translateName(t, conversation.otherName)}</span>
                <span className="shrink-0 text-xs text-muted">{dateFormat.format(new Date(conversation.lastMessageAt))}</span>
              </span>
              <span className="flex items-center justify-between gap-3 text-sm">
                <span className="truncate">{conversation.articleTitle}</span>
                {conversation.orderStep && (
                  <span
                    className={`shrink-0 rounded-md px-2 py-0.5 text-xs font-semibold ${
                      conversation.orderStep === "Received" ? "bg-success-soft text-success" : "bg-warning-soft text-warning"
                    }`}
                  >
                    {t(STEP_LABEL[conversation.orderStep])}
                  </span>
                )}
              </span>
              <span className="flex items-center justify-between gap-3 text-sm">
                <span className={`truncate ${conversation.unreadCount > 0 ? "font-semibold" : "text-muted"}`}>{conversation.lastMessage && translateMessage(t, conversation.lastMessage)}</span>
                {conversation.unreadCount > 0 && (
                  <span className="shrink-0 rounded-full bg-brand px-2 py-0.5 text-xs font-bold text-on-brand">
                    {conversation.unreadCount}
                    <span className="sr-only"> {conversation.unreadCount > 1 ? t("non lus") : t("non lu")}</span>
                  </span>
                )}
              </span>
            </Link>
          </li>
        );
      })}
    </ul>
  );
}
