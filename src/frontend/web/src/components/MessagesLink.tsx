"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useCallback, useState } from "react";
import { getUnreadCount } from "@/lib/api/chat";
import { navLinkClass } from "@/lib/nav-link";
import { useChatUpdates } from "@/lib/use-chat-updates";
import { useI18n, type I18n } from "@/lib/i18n";

/** Lien du menu vers les messages, avec le nombre de messages non lus. */
export function MessagesLink() {
  const { t }: I18n = useI18n();
  const active: boolean = usePathname()?.startsWith("/messages") ?? false;
  const [unread, setUnread] = useState<number>(0);
  useChatUpdates(useCallback(async (token: string): Promise<void> => setUnread(await getUnreadCount(token)), []));

  return (
    <Link href="/messages" aria-current={active ? "page" : undefined} className={navLinkClass(active)}>
      {t("Messages")}
      {unread > 0 && (
        <>
          {" "}
          <span className="rounded-full bg-brand px-2 py-0.5 text-xs font-bold text-on-brand">
            {unread}
            <span className="sr-only"> {unread > 1 ? t("non lus") : t("non lu")}</span>
          </span>
        </>
      )}
    </Link>
  );
}
