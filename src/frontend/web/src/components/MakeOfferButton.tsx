"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { MIN_OFFER, OfferDialog } from "@/components/OfferDialog";
import type { Article } from "@/lib/api/catalog";
import { openConversation } from "@/lib/api/chat";
import { makeOffer } from "@/lib/api/offers";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

/** Sur la page de l'article : propose un prix, puis ouvre la conversation où le vendeur répondra. */
export function MakeOfferButton({ article }: Readonly<{ article: Article }>) {
  const { t }: I18n = useI18n();
  const { auth, getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [open, setOpen] = useState<boolean>(false);
  if (!auth || article.price <= MIN_OFFER) return null;
  const buyerId: string = auth.userId;

  async function submit(amount: number): Promise<void> {
    const token: string = await getToken();
    await makeOffer(token, article.id, buyerId, amount);
    // L'offre est partie : si la conversation ne s'ouvre pas, elle reste accessible dans les messages.
    const conversationId: string | null = await openConversation(token, article.id).catch(() => null);
    router.push(conversationId ? `/messages/${conversationId}` : "/messages");
  }

  return (
    <>
      <button type="button" onClick={() => setOpen(true)} className="btn-quiet">
        {t("Faire une offre")}
      </button>
      {open && <OfferDialog article={article} onSubmit={submit} onClose={() => setOpen(false)} />}
    </>
  );
}
