"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { openConversation } from "@/lib/api/chat";
import { createOrder } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";

export function BuyButton({ articleId, label = "Acheter" }: Readonly<{ articleId: string; label?: string }>) {
  const { auth, getToken } = useAuth();
  const router = useRouter();
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (!auth) {
    return (
      <p className="text-sm text-muted">
        <Link href="/login" className="link">
          Connectez-vous
        </Link>{" "}
        pour acheter cet article.
      </p>
    );
  }

  async function handleBuy() {
    setError(null);
    setPending(true);
    try {
      const token: string = await getToken();
      const { orderId }: { orderId: string } = await createOrder(token, articleId);
      // La livraison sera suivie dans les messages. Un échec n'empêche pas l'achat : le serveur ouvrira le fil lui-même.
      openConversation(token, articleId).catch(() => undefined);
      router.push(`/commandes/${orderId}`);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Impossible de lancer le paiement.");
      setPending(false);
    }
  }

  return (
    <div className="flex flex-col gap-2">
      <button
        type="button"
        onClick={handleBuy}
        disabled={pending}
        className="btn"
      >
        {pending ? "Un instant…" : label}
      </button>
      {error && <p role="alert" className="alert">{error}</p>}
    </div>
  );
}
