"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { CardPayment } from "@/components/CardPayment";
import { confirmReception, confirmShipping, getOrder, orderStatusLabel, type Order } from "@/lib/api/orders";
import { OrderProgress } from "@/components/OrderProgress";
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

  if (loading) return <p className="text-sm text-muted">Chargement…</p>;
  if (!auth) {
    return (
      <p className="text-sm">
        <Link href="/login" className="link">
          Connectez-vous
        </Link>{" "}
        pour consulter votre commande.
      </p>
    );
  }
  // Une actualisation ratée ne doit pas effacer la page : l'acheteur est peut-être en train de payer.
  if (error && !order) return <p className="alert">{error}</p>;
  if (!order) return <p className="text-sm text-muted">Chargement de la commande…</p>;

  const isSeller: boolean = order.sellerId === auth.userId;
  const step: Step | null = nextStep(order, isSeller);

  return (
    <section className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <h1 className="title">{isSeller ? "Vente" : "Commande"}</h1>
      <p className="-mt-4 text-lg text-muted">{order.articleTitle}</p>
      <OrderProgress status={order.status} />
      <p role="status" className="text-lg font-bold">
        {orderStatusLabel[order.status]}
        {pending && paymentSent && ", confirmation du paiement en cours…"}
      </p>
      <dl className="grid max-w-md grid-cols-[1fr_auto] gap-x-8 gap-y-2 border-y-2 border-line py-4 [&_dd]:text-right">
        <dt className="text-muted">Article</dt>
        <dd>{currency.format(order.itemPrice)}</dd>
        {isSeller ? (
          <>
            {/* Anciennes ventes : le port était aussi versé au vendeur. */}
            {order.sellerAmount + order.commissionAmount - order.itemPrice > 0.001 && (
              <>
                <dt className="text-muted">Frais de port</dt>
                <dd>{currency.format(order.shippingCost)}</dd>
              </>
            )}
            <dt className="text-muted">Commission Collector</dt>
            <dd>{currency.format(-order.commissionAmount)}</dd>
            <dt className="font-medium">Vous recevez</dt>
            <dd className="text-xl font-extrabold">{currency.format(order.sellerAmount)}</dd>
          </>
        ) : (
          <>
            <dt className="text-muted">Frais de port</dt>
            <dd>{currency.format(order.shippingCost)}</dd>
            <dt className="font-medium">Total</dt>
            <dd className="text-xl font-extrabold">{currency.format(order.totalAmount)}</dd>
          </>
        )}
      </dl>
      {step && (
        <div className="panel flex flex-col gap-3">
          <p>{step.text}</p>
          {step.button && (
            <button
              type="button"
              onClick={() => handleStep(step)}
              disabled={confirming}
              className="btn"
            >
              {confirming ? "Un instant…" : step.button}
            </button>
          )}
          {error && (
            <p role="alert" className="alert">
              {error}
            </p>
          )}
        </div>
      )}
      {pending && !paymentSent && <CardPayment orderId={id} onPaid={() => setPaymentSent(true)} />}
      <Link href="/" className="link text-sm">
        Retour au catalogue
      </Link>
    </section>
  );
}
