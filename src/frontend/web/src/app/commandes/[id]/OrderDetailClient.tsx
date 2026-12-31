"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { CardPayment } from "@/components/CardPayment";
import { getOrder, orderStatusLabel, type Order } from "@/lib/api/orders";
import { OrderProgress } from "@/components/OrderProgress";
import { RateOrder } from "@/components/RateOrder";
import { OrderStepPanel } from "@/components/OrderStepPanel";
import { useAuth } from "@/lib/auth-context";

const currency = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });
const POLL_INTERVAL_MS = 3000;

export function OrderDetailClient({ id }: { id: string }) {
  const { auth, loading, getToken } = useAuth();
  const [order, setOrder] = useState<Order | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [paymentSent, setPaymentSent] = useState<boolean>(false);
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

  return (
    <section className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <h1 className="title">{isSeller ? "Vente" : "Commande"}</h1>
      <p className="-mt-4 text-lg text-muted">{order.articleTitle}</p>
      <OrderProgress status={order.status} />
      <p role="status" className="text-lg font-bold">
        {orderStatusLabel[order.status]}
        {pending && paymentSent && ", confirmation du paiement en cours…"}
      </p>
      <dl className="grid max-w-md grid-cols-[1fr_auto] gap-x-8 gap-y-2 border-y border-line py-4 [&_dd]:text-right">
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
            <dd className="text-lg font-bold">{currency.format(order.sellerAmount)}</dd>
          </>
        ) : (
          <>
            <dt className="text-muted">Frais de port</dt>
            <dd>{currency.format(order.shippingCost)}</dd>
            <dt className="font-medium">Total</dt>
            <dd className="text-lg font-bold">{currency.format(order.totalAmount)}</dd>
          </>
        )}
      </dl>
      <OrderStepPanel order={order} isSeller={isSeller} onChange={setOrder} />
      {order.paidAt && <RateOrder order={order} isSeller={isSeller} />}
      {pending && !paymentSent && <CardPayment orderId={id} onPaid={() => setPaymentSent(true)} />}
      <Link href="/" className="link text-sm">
        Retour au catalogue
      </Link>
    </section>
  );
}
