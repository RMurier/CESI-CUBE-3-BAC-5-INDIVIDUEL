"use client";

import { useState } from "react";
import { confirmReception, confirmShipping, type Order } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };

interface Step {
  text: string;
  /** Absent quand c'est à l'autre personne d'agir. */
  button?: string;
  question?: string;
  confirm?: (token: string, id: string) => Promise<Order>;
}

/** Ce qu'il reste à faire, selon que l'on est le vendeur ou l'acheteur. */
function nextStep(order: Order, isSeller: boolean, { t, locale }: I18n): Step | null {
  const amount: string = new Intl.NumberFormat(locale, CURRENCY).format(order.sellerAmount);
  if (order.status === "Paid") {
    return isSeller
      ? {
          text: t("Envoyez le colis puis confirmez l'envoi. Vous recevrez {0} quand l'acheteur l'aura reçu.", amount),
          button: t("J'ai envoyé le colis"),
          question: t("Confirmer que le colis est parti ?"),
          confirm: confirmShipping,
        }
      : { text: t("Le vendeur prépare votre colis. Votre argent est gardé par Collector jusqu'à la réception.") };
  }
  if (order.status === "Shipped") {
    return isSeller
      ? { text: t("En attente de la réception par l'acheteur. Vous recevrez ensuite {0}.", amount) }
      : {
          text: t("Votre colis est en route. Confirmez quand vous l'avez reçu et vérifié : le vendeur sera alors payé."),
          button: t("J'ai reçu le colis"),
          question: t("Confirmer la réception ? Le vendeur sera payé, c'est définitif."),
          confirm: confirmReception,
        };
  }
  if (order.status === "Received") {
    return { text: isSeller ? t("Vente terminée : {0} arrivent dans votre portefeuille.", amount) : t("Commande terminée. Merci pour votre achat !") };
  }
  return null;
}

/** Prochaine action de la livraison, affichée sur la commande et dans la conversation. */
export function OrderStepPanel({ order, isSeller, onChange }: Readonly<{ order: Order; isSeller: boolean; onChange: (order: Order) => void }>) {
  const i18n: I18n = useI18n();
  const { t }: I18n = i18n;
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [confirming, setConfirming] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const step: Step | null = nextStep(order, isSeller, i18n);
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
          {t("Numéro de suivi :")}{" "}<span className="font-semibold text-foreground">{order.trackingNumber}</span>
        </p>
      )}
      {step.button && (
        <button type="button" onClick={() => handleConfirm(step)} disabled={confirming} className="btn">
          {confirming ? t("Un instant…") : step.button}
        </button>
      )}
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
    </div>
  );
}
