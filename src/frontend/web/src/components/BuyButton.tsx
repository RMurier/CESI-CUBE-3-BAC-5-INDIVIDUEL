"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { createOrder } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";

export function BuyButton({ articleId }: { articleId: string }) {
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
      const { orderId }: { orderId: string } = await createOrder(await getToken(), articleId);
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
        {pending ? "Un instant…" : "Acheter"}
      </button>
      {error && <p className="alert">{error}</p>}
    </div>
  );
}
