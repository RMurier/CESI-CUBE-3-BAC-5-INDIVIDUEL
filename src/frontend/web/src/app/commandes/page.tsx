"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { listMyOrders, listMySales, orderStatusLabel, type Order } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };

function OrderList({ orders, amountOf }: Readonly<{ orders: Order[]; amountOf: (order: Order) => number }>) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  return (
    <ul className="flex flex-col gap-2">
      {orders.map((order: Order) => (
        <li key={order.id}>
          <Link
            href={`/commandes/${order.id}`}
            className="row flex flex-wrap items-center justify-between gap-x-4 gap-y-1"
          >
            <span className="font-semibold">{order.articleTitle}</span>{" "}
            <span className="text-right text-sm text-muted">
              {currency.format(amountOf(order))} · {t(orderStatusLabel[order.status])}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

export default function OrdersPage() {
  const { t }: I18n = useI18n();
  const { auth, loading, getToken } = useAuth();
  const [orders, setOrders] = useState<Order[] | null>(null);
  const [sales, setSales] = useState<Order[]>([]);
  const [error, setError] = useState<string | null>(null);
  const loggedIn = !!auth;

  useEffect(() => {
    if (!loggedIn) return;
    getToken()
      .then((token: string) => Promise.all([listMyOrders(token), listMySales(token).catch((): Order[] => [])]))
      .then(([purchases, sold]: [Order[], Order[]]) => {
        setOrders(purchases);
        setSales(sold);
      })
      .catch((err: Error) => setError(err.message));
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [loggedIn]);

  if (loading) return <p className="text-sm text-muted">{t("Chargement…")}</p>;
  if (!auth) {
    return (
      <p className="text-sm">
        <Link href="/login" className="link">
          {t("Connectez-vous")}
        </Link>{" "}
        {t("pour consulter vos commandes.")}
      </p>
    );
  }
  if (error) return <p className="alert">{t(error)}</p>;
  if (!orders) return <p className="text-sm text-muted">{t("Chargement de vos commandes…")}</p>;

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-10">
      <section className="flex flex-col gap-4">
        <h1 className="title">{t("Mes commandes")}</h1>
        {orders.length === 0 ? (
          <p className="text-sm text-muted">{t("Aucune commande pour le moment.")}</p>
        ) : (
          <OrderList orders={orders} amountOf={(order: Order) => order.totalAmount} />
        )}
      </section>
      {sales.length > 0 && (
        <section className="flex flex-col gap-4">
          <h2 className="text-xl font-semibold">{t("Mes ventes")}</h2>
          <OrderList orders={sales} amountOf={(order: Order) => order.sellerAmount} />
        </section>
      )}
    </div>
  );
}
