"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { openConversation } from "@/lib/api/chat";
import { useAuth } from "@/lib/auth-context";

/** Ouvre la conversation avec le vendeur de l'article. Un visiteur passe d'abord par la connexion. */
export function ContactSellerButton({ articleId }: Readonly<{ articleId: string }>) {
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
        className="w-fit rounded-full border border-black/[.08] px-6 py-2.5 text-sm font-medium transition-colors hover:bg-black/[.04] disabled:opacity-60 dark:border-white/[.145] dark:hover:bg-[#1a1a1a]"
      >
        {pending ? "Un instant…" : "Envoyer un message au vendeur"}
      </button>
      {error && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          {error}
        </p>
      )}
    </div>
  );
}
