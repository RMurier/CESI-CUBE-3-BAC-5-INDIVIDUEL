"use client";

import { usePathname, useRouter } from "next/navigation";
import { useEffect } from "react";
import { ConversationList } from "@/components/ConversationList";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

/** Liste à gauche et conversation à droite ; sur téléphone, l'une ou l'autre. */
export default function MessagesLayout({ children }: LayoutProps<"/messages">) {
  const { t }: I18n = useI18n();
  const { auth, loading }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const listOnly: boolean = usePathname() === "/messages";

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  return (
    <div className="grid flex-1 items-start gap-8 lg:grid-cols-[20rem_minmax(0,1fr)]">
      <section aria-label={t("Mes conversations")} className={`flex-col gap-4 ${listOnly ? "flex" : "hidden lg:flex"}`}>
        {listOnly ? <h1 className="title">{t("Messages")}</h1> : <p className="title">{t("Messages")}</p>}
        <ConversationList />
      </section>
      <div className={listOnly ? "hidden lg:block" : ""}>{children}</div>
    </div>
  );
}
