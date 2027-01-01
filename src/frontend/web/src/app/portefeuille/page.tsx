"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { PayoutSetup } from "@/components/PayoutSetup";
import { getWallet, requestPayout, type Wallet, type WalletPayout, type WalletPayoutState, type WalletSale } from "@/lib/api/wallet";
import { orderStatusLabel } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };
const DATE_FORMAT: Intl.DateTimeFormatOptions = { dateStyle: "medium" };

/** Virement minimal imposé par Stripe en France. */
const MINIMUM_PAYOUT: number = 1;

interface Movement {
  id: string;
  date: string;
  label: string;
  detail: string | null;
  /** Page de la commande, pour une vente. */
  href: string | null;
  /** Positif pour une vente, négatif pour un virement, null si l'argent est revenu dans le solde. */
  amount: number | null;
}

const PAYOUT_LABELS: Record<WalletPayoutState, string> = {
  InProgress: "Virement en cours",
  Paid: "Virement envoyé sur votre RIB",
  Failed: "Virement refusé",
};

function payoutDetail(payout: WalletPayout, { t, locale }: I18n): string | null {
  if (payout.state === "InProgress") {
    return t("Arrivée prévue le {0}", new Intl.DateTimeFormat(locale, DATE_FORMAT).format(new Date(payout.expectedAt)));
  }
  return payout.state === "Failed" ? t("L'argent est revenu dans votre portefeuille. Vérifiez votre RIB.") : null;
}

function movementsOf(wallet: Wallet, i18n: I18n): Movement[] {
  const { t }: I18n = i18n;
  const sales: Movement[] = wallet.sales.map((sale: WalletSale) => ({
    id: sale.orderId,
    date: sale.paidAt,
    label: t("Vente : {0}", sale.articleTitle),
    detail: t(orderStatusLabel[sale.status]),
    href: `/commandes/${sale.orderId}`,
    amount: sale.amount,
  }));
  const payouts: Movement[] = wallet.payouts.map((payout: WalletPayout) => ({
    id: payout.id,
    date: payout.createdAt,
    label: t(PAYOUT_LABELS[payout.state]),
    detail: payoutDetail(payout, i18n),
    href: null,
    amount: payout.state === "Failed" ? null : -payout.amount,
  }));
  return [...sales, ...payouts].sort((a: Movement, b: Movement) => Date.parse(b.date) - Date.parse(a.date));
}

function MovementList({ movements }: Readonly<{ movements: Movement[] }>) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, DATE_FORMAT);
  if (movements.length === 0) return <p className="text-sm text-muted">{t("Aucun mouvement pour l'instant.")}</p>;
  return (
    <ul className="flex flex-col divide-y divide-line">
      {movements.map((movement: Movement) => (
        <li key={movement.id} className="flex items-center justify-between gap-4 py-3">
          <div>
            {movement.href ? (
              <Link href={movement.href} className="link">
                {movement.label}
              </Link>
            ) : (
              <p>{movement.label}</p>
            )}
            <p className="text-sm text-muted">
              {dateFormat.format(new Date(movement.date))}
              {movement.detail && `. ${movement.detail}`}
            </p>
          </div>
          {movement.amount !== null && (
            <p className={`whitespace-nowrap font-medium ${movement.amount > 0 ? "text-success" : ""}`}>
              {movement.amount > 0 && "+"}
              {currency.format(movement.amount)}
            </p>
          )}
        </li>
      ))}
    </ul>
  );
}

export default function WalletPage() {
  const i18n: I18n = useI18n();
  const { t, locale }: I18n = i18n;
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  const { auth, loading, getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [wallet, setWallet] = useState<Wallet | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [confirmation, setConfirmation] = useState<string | null>(null);
  const [pending, setPending] = useState<boolean>(false);

  const isSeller: boolean = auth?.roles.includes("Seller") ?? false;

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  useEffect(() => {
    if (!isSeller) return;
    getToken()
      .then(getWallet)
      .then(setWallet)
      .catch((err: Error) => setError(err.message));
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [isSeller]);

  async function handlePayout(): Promise<void> {
    if (!wallet || !window.confirm(t("Virer tout votre argent disponible ({0}) vers votre RIB ?", currency.format(wallet.available)))) return;
    setError(null);
    setConfirmation(null);
    setPending(true);
    try {
      const { amount }: { amount: number } = await requestPayout(await getToken());
      setConfirmation(t("Virement de {0} lancé. Il arrive sur votre compte sous quelques jours.", currency.format(amount)));
      // Le virement est parti : ne plus proposer ce montant, même si la relecture échoue.
      setWallet({ ...wallet, available: 0 });
    } catch (err) {
      setError(err instanceof Error ? err.message : "Le virement n'a pas pu être lancé.");
    } finally {
      // Relu aussi après un échec : le virement a pu partir d'un autre onglet ou malgré une coupure.
      await getToken().then(getWallet).then(setWallet).catch(() => undefined);
      setPending(false);
    }
  }

  if (loading || !auth) return <p className="text-sm text-muted">{t("Chargement…")}</p>;
  if (!isSeller) {
    return (
      <p>
        {t("Le portefeuille est réservé aux vendeurs.")}{" "}
        <Link href="/compte" className="link">
          {t("Devenir vendeur")}
        </Link>
      </p>
    );
  }

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-10">
      <h1 className="title">{t("Mon portefeuille")}</h1>

      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
      {confirmation && (
        <p role="status" className="success">
          {confirmation}
        </p>
      )}
      {!wallet && !error && <p className="text-sm text-muted">{t("Chargement…")}</p>}

      {wallet && (
        <>
          <section className="flex flex-col gap-5 panel">
            <h2 className="subtitle">{t("Argent disponible")}</h2>
            <p className="text-4xl font-bold">{currency.format(wallet.available)}</p>
            <button
              type="button"
              onClick={handlePayout}
              disabled={pending || wallet.available < MINIMUM_PAYOUT}
              className="btn"
            >
              {pending ? t("Virement en cours…") : t("Virer vers mon RIB")}
            </button>
            <dl className="grid gap-4 border-t border-line pt-5 text-sm sm:grid-cols-3">
              <div>
                <dt className="font-medium">{t("Gardé par Collector jusqu'à la réception")}</dt>
                <dd className="text-lg font-semibold">{currency.format(wallet.awaitingReception)}</dd>
              </div>
              <div>
                <dt className="font-medium">{t("Versé, bientôt disponible")}</dt>
                <dd className="text-lg font-semibold">{currency.format(wallet.pending)}</dd>
              </div>
              <div>
                <dt className="font-medium">{t("Total gagné, hors frais de port et commission déduite")}</dt>
                <dd className="text-lg font-semibold">{currency.format(wallet.totalEarned)}</dd>
              </div>
            </dl>
            <p className="text-sm">
              {t("L'argent d'une vente arrive ici quand l'acheteur confirme la réception. Selon sa carte, il peut rester quelques jours en attente. Le virement est possible à partir de 1 €. Pensez à le faire dans les 90 jours.")}
            </p>
          </section>

          <section className="flex flex-col gap-3">
            <h2 className="subtitle">{t("Mouvements")}</h2>
            <MovementList movements={movementsOf(wallet, i18n)} />
          </section>
        </>
      )}

      <PayoutSetup />
    </div>
  );
}
