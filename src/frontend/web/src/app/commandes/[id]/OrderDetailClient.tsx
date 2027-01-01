"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { CardPayment } from "@/components/CardPayment";
import { getOrder, orderStatusLabel, type Order } from "@/lib/api/orders";
import { OrderProgress } from "@/components/OrderProgress";
import { RateOrder } from "@/components/RateOrder";
import { OrderStepPanel } from "@/components/OrderStepPanel";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };
const POLL_INTERVAL_MS = 3000;

export function OrderDetailClient({ id }: { id: string }) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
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

  if (loading) return <p className="text-sm text-muted">{t("Chargement…")}</p>;
  if (!auth) {
    return (
      <p className="text-sm">
        <Link href="/login" className="link">
          {t("Connectez-vous")}
        </Link>{" "}
        {t("pour consulter votre commande.")}
      </p>
    );
  }
  // Une actualisation ratée ne doit pas effacer la page : l'acheteur est peut-être en train de payer.
  if (error && !order) return <p className="alert">{t(error)}</p>;
  if (!order) return <p className="text-sm text-muted">{t("Chargement de la commande…")}</p>;

  const isSeller: boolean = order.sellerId === auth.userId;

  return (
    <section className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <h1 className="title">{isSeller ? t("Vente") : t("Commande")}</h1>
      <p className="-mt-4 text-lg text-muted">{order.articleTitle}</p>
      <OrderProgress status={order.status} />
      <p role="status" className="text-lg font-bold">
        {t(orderStatusLabel[order.status])}
        {pending && paymentSent && t(", confirmation du paiement en cours…")}
      </p>
      <dl className="grid max-w-md grid-cols-[1fr_auto] gap-x-8 gap-y-2 border-y border-line py-4 [&_dd]:text-right">
        <dt className="text-muted">{t("Article")}</dt>
        <dd>{currency.format(order.itemPrice)}</dd>
        {isSeller ? (
          <>
            {/* Anciennes ventes : le port était aussi versé au vendeur. */}
            {order.sellerAmount + order.commissionAmount - order.itemPrice > 0.001 && (
              <>
                <dt className="text-muted">{t("Frais de port")}</dt>
                <dd>{currency.format(order.shippingCost)}</dd>
              </>
            )}
            <dt className="text-muted">{t("Commission Collector")}</dt>
            <dd>{currency.format(-order.commissionAmount)}</dd>
            <dt className="font-medium">{t("Vous recevez")}</dt>
            <dd className="text-lg font-bold">{currency.format(order.sellerAmount)}</dd>
          </>
        ) : (
          <>
            <dt className="text-muted">{t("Frais de port")}</dt>
            <dd>{currency.format(order.shippingCost)}</dd>
            <dt className="font-medium">{t("Total")}</dt>
            <dd className="text-lg font-bold">{currency.format(order.totalAmount)}</dd>
          </>
        )}
      </dl>
      <OrderStepPanel order={order} isSeller={isSeller} onChange={setOrder} />
      {order.paidAt && <RateOrder order={order} isSeller={isSeller} />}
      {pending && !paymentSent && <CardPayment orderId={id} onPaid={() => setPaymentSent(true)} />}
      <Link href="/" className="link text-sm">
        {t("Retour au catalogue")}
      </Link>
    </section>
  );
}
