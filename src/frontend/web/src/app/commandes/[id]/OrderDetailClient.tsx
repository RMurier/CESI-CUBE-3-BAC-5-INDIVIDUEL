"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { CardPayment } from "@/components/CardPayment";
import { confirmReception, confirmShipping, getOrder, orderStatusLabel, type Order } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";

const currency = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });
const POLL_INTERVAL_MS = 3000;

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

export function OrderDetailClient({ id }: { id: string }) {
  const { auth, loading, getToken } = useAuth();
  const [order, setOrder] = useState<Order | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [paymentSent, setPaymentSent] = useState<boolean>(false);
  const [confirming, setConfirming] = useState<boolean>(false);
  const loggedIn = !!auth;

  // Après le paiement, la confirmation arrive par webhook (asynchrone) : on interroge la commande
  // tant qu'elle est "Pending" plutôt que de faire confiance au navigateur.
  const pending = order?.status === "Pending";
  const done = order !== null && !pending;
  useEffect(() => {
    if (!loggedIn) return;
    let cancelled = false;
    const load = () =>
      getToken()
        .then((token) => getOrder(token, id))
        .then((o) => {
          if (cancelled) return;
          setOrder(o);
          setError(null);
        })
        .catch((err: Error) => !cancelled && setError(err.message));
    load();
    if (done) {
      return () => {
        cancelled = true;
      };
    }
    const interval = setInterval(load, POLL_INTERVAL_MS);
    return () => {
      cancelled = true;
      clearInterval(interval);
    };
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id, loggedIn, done]);

  async function handleStep(step: Step): Promise<void> {
    if (!step.confirm || !window.confirm(step.question)) return;
    setError(null);
    setConfirming(true);
    try {
      setOrder(await step.confirm(await getToken(), id));
    } catch (err) {
      setError(err instanceof Error ? err.message : "La confirmation n'a pas été enregistrée. Réessayez.");
    } finally {
      setConfirming(false);
    }
  }

  if (loading) return <p className="text-sm text-zinc-500">Chargement…</p>;
  if (!auth) {
    return (
      <p className="text-sm">
        <Link href="/login" className="font-medium underline">
          Connectez-vous
        </Link>{" "}
        pour consulter votre commande.
      </p>
    );
  }
  // Une actualisation ratée ne doit pas effacer la page : l'acheteur est peut-être en train de payer.
  if (error && !order) return <p className="text-sm text-red-600 dark:text-red-400">{error}</p>;
  if (!order) return <p className="text-sm text-zinc-500">Chargement de la commande…</p>;

  const isSeller: boolean = order.sellerId === auth.userId;
  const step: Step | null = nextStep(order, isSeller);

  return (
    <section className="flex flex-col gap-4">
      <h1 className="text-3xl font-semibold tracking-tight">{isSeller ? "Vente" : "Commande"}</h1>
      <p className="text-lg">{order.articleTitle}</p>
      <p role="status" className="text-sm font-medium">
        {orderStatusLabel[order.status]}
        {pending && paymentSent && ", confirmation du paiement en cours…"}
      </p>
      <dl className="grid w-fit grid-cols-2 gap-x-8 gap-y-1 text-sm">
        <dt className="text-zinc-500">Article</dt>
        <dd>{currency.format(order.itemPrice)}</dd>
        {isSeller ? (
          <>
            {/* Anciennes ventes : le port était aussi versé au vendeur. */}
            {order.sellerAmount + order.commissionAmount - order.itemPrice > 0.001 && (
              <>
                <dt className="text-zinc-500">Frais de port</dt>
                <dd>{currency.format(order.shippingCost)}</dd>
              </>
            )}
            <dt className="text-zinc-500">Commission Collector</dt>
            <dd>{currency.format(-order.commissionAmount)}</dd>
            <dt className="font-medium">Vous recevez</dt>
            <dd className="font-medium">{currency.format(order.sellerAmount)}</dd>
          </>
        ) : (
          <>
            <dt className="text-zinc-500">Frais de port</dt>
            <dd>{currency.format(order.shippingCost)}</dd>
            <dt className="font-medium">Total</dt>
            <dd className="font-medium">{currency.format(order.totalAmount)}</dd>
          </>
        )}
      </dl>
      {step && (
        <div className="flex flex-col gap-3 rounded-xl border border-black/[.08] p-5 dark:border-white/[.145]">
          <p>{step.text}</p>
          {step.button && (
            <button
              type="button"
              onClick={() => handleStep(step)}
              disabled={confirming}
              className="w-fit rounded-full bg-foreground px-5 py-2 text-background disabled:opacity-50"
            >
              {confirming ? "Un instant…" : step.button}
            </button>
          )}
          {error && (
            <p role="alert" className="text-sm text-red-600 dark:text-red-400">
              {error}
            </p>
          )}
        </div>
      )}
      {pending && !paymentSent && <CardPayment orderId={id} onPaid={() => setPaymentSent(true)} />}
      <Link href="/" className="text-sm underline">
        Retour au catalogue
      </Link>
    </section>
  );
}
