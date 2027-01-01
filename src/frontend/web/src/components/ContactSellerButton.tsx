"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { openConversation } from "@/lib/api/chat";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

/** Ouvre la conversation avec le vendeur de l'article. Un visiteur passe d'abord par la connexion. */
export function ContactSellerButton({ articleId }: Readonly<{ articleId: string }>) {
  const { t }: I18n = useI18n();
  const { auth, getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  async function handleClick(): Promise<void> {
    if (!auth) {
      router.push("/login");
      return;
    }
    setError(null);
    setPending(true);
    try {
      router.push(`/messages/${await openConversation(await getToken(), articleId)}`);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Impossible de contacter le vendeur.");
      setPending(false);
    }
  }

  return (
    <div className="flex flex-col gap-2">
      <button
        type="button"
        onClick={handleClick}
        disabled={pending}
        className="btn-quiet"
      >
        {pending ? t("Un instant…") : t("Envoyer un message au vendeur")}
      </button>
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
    </div>
  );
}
