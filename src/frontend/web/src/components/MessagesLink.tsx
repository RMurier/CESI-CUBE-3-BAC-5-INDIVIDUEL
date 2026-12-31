"use client";

import Link from "next/link";
import { useCallback, useState } from "react";
import { getUnreadCount } from "@/lib/api/chat";
import { useChatUpdates } from "@/lib/use-chat-updates";

/** Lien du menu vers les messages, avec le nombre de messages non lus. */
export function MessagesLink() {
  const [unread, setUnread] = useState<number>(0);
  useChatUpdates(useCallback(async (token: string): Promise<void> => setUnread(await getUnreadCount(token)), []));

  return (
    <Link href="/messages" className="text-zinc-600 hover:text-foreground dark:text-zinc-400">
      Messages
      {unread > 0 && (
        <>
          {" "}
          <span className="rounded-full bg-foreground px-2 py-0.5 text-xs text-background">
            {unread}
            <span className="sr-only"> {unread > 1 ? "non lus" : "non lu"}</span>
          </span>
        </>
      )}
    </Link>
  );
}
