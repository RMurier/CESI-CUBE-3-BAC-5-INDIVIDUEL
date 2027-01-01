"use client";

import { useState } from "react";
import { confirmReception, confirmShipping, type Order } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

interface Step {
  text: string;
  /** Absent quand c'est à l'autre personne d'agir. */
  button?: string;
  question?: string;
  confirm?: (token: string, id: string) => Promise<Order>;
}

/** Ce qu'il reste à faire, selon que l'on est le vendeur ou l'acheteur. */
function nextStep(order: Order, isSeller: boolean): Step | null {
  const amount: string = currency.format(order.sellerAmount);
  if (order.status === "Paid") {
    return isSeller
      ? {
          text: `Envoyez le colis puis confirmez l'envoi. Vous recevrez ${amount} quand l'acheteur l'aura reçu.`,
          button: "J'ai envoyé le colis",
          question: "Confirmer que le colis est parti ?",
          confirm: confirmShipping,
        }
      : { text: "Le vendeur prépare votre colis. Votre argent est gardé par Collector jusqu'à la réception." };
  }
  if (order.status === "Shipped") {
    return isSeller
      ? { text: `En attente de la réception par l'acheteur. Vous recevrez ensuite ${amount}.` }
      : {
          text: "Votre colis est en route. Confirmez quand vous l'avez reçu et vérifié : le vendeur sera alors payé.",
          button: "J'ai reçu le colis",
          question: "Confirmer la réception ? Le vendeur sera payé, c'est définitif.",
          confirm: confirmReception,
        };
  }
  if (order.status === "Received") {
    return { text: isSeller ? `Vente terminée : ${amount} arrivent dans votre portefeuille.` : "Commande terminée. Merci pour votre achat !" };
  }
  return null;
}

/** Prochaine action de la livraison, affichée sur la commande et dans la conversation. */
export function OrderStepPanel({ order, isSeller, onChange }: Readonly<{ order: Order; isSeller: boolean; onChange: (order: Order) => void }>) {
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [confirming, setConfirming] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const step: Step | null = nextStep(order, isSeller);
  if (!step) return null;

  async function handleConfirm({ confirm, question }: Step): Promise<void> {
    if (!confirm || !window.confirm(question)) return;
    setError(null);
    setConfirming(true);
    try {
      onChange(await confirm(await getToken(), order.id));
    } catch (err) {
      setError(err instanceof Error ? err.message : "La confirmation n'a pas été enregistrée. Réessayez.");
    } finally {
      setConfirming(false);
    }
  }

  return (
    <div className="panel flex flex-col gap-3">
      <p>{step.text}</p>
      {order.trackingNumber && (
        <p className="text-sm text-muted">
          Numéro de suivi : <span className="font-semibold text-foreground">{order.trackingNumber}</span>
        </p>
      )}
      {step.button && (
        <button type="button" onClick={() => handleConfirm(step)} disabled={confirming} className="btn">
          {confirming ? "Un instant…" : step.button}
        </button>
      )}
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
    </div>
  );
}
