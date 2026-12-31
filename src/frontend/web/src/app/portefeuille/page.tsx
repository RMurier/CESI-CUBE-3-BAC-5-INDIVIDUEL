"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { PayoutSetup } from "@/components/PayoutSetup";
import { getWallet, requestPayout, type Wallet, type WalletPayout, type WalletPayoutState, type WalletSale } from "@/lib/api/wallet";
import { orderStatusLabel } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });
const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat("fr-FR", { dateStyle: "medium" });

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

function payoutDetail(payout: WalletPayout): string | null {
  if (payout.state === "InProgress") return `Arrivée prévue le ${dateFormat.format(new Date(payout.expectedAt))}`;
  return payout.state === "Failed" ? "L'argent est revenu dans votre portefeuille. Vérifiez votre RIB." : null;
}

function movementsOf(wallet: Wallet): Movement[] {
  const sales: Movement[] = wallet.sales.map((sale: WalletSale) => ({
    id: sale.orderId,
    date: sale.paidAt,
    label: `Vente : ${sale.articleTitle}`,
    detail: orderStatusLabel[sale.status],
    href: `/commandes/${sale.orderId}`,
    amount: sale.amount,
  }));
  const payouts: Movement[] = wallet.payouts.map((payout: WalletPayout) => ({
    id: payout.id,
    date: payout.createdAt,
    label: PAYOUT_LABELS[payout.state],
    detail: payoutDetail(payout),
    href: null,
    amount: payout.state === "Failed" ? null : -payout.amount,
  }));
  return [...sales, ...payouts].sort((a: Movement, b: Movement) => Date.parse(b.date) - Date.parse(a.date));
}

function MovementList({ movements }: Readonly<{ movements: Movement[] }>) {
  if (movements.length === 0) return <p className="text-sm text-zinc-600 dark:text-zinc-400">Aucun mouvement pour l&apos;instant.</p>;
  return (
    <ul className="flex flex-col divide-y divide-black/[.08] dark:divide-white/[.145]">
      {movements.map((movement: Movement) => (
        <li key={movement.id} className="flex items-center justify-between gap-4 py-3">
          <div>
            {movement.href ? (
              <Link href={movement.href} className="underline">
                {movement.label}
              </Link>
            ) : (
              <p>{movement.label}</p>
            )}
            <p className="text-sm text-zinc-600 dark:text-zinc-400">
              {dateFormat.format(new Date(movement.date))}
              {movement.detail && `. ${movement.detail}`}
            </p>
          </div>
          {movement.amount !== null && (
            <p className={`whitespace-nowrap font-medium ${movement.amount > 0 ? "text-emerald-700 dark:text-emerald-400" : ""}`}>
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
    if (!wallet || !window.confirm(`Virer tout votre argent disponible (${currency.format(wallet.available)}) vers votre RIB ?`)) return;
    setError(null);
    setConfirmation(null);
    setPending(true);
    try {
      const { amount }: { amount: number } = await requestPayout(await getToken());
      setConfirmation(`Virement de ${currency.format(amount)} lancé. Il arrive sur votre compte sous quelques jours.`);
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

  if (loading || !auth) return <p className="text-sm text-zinc-500">Chargement…</p>;
  if (!isSeller) {
    return (
      <p>
        Le portefeuille est réservé aux vendeurs.{" "}
        <Link href="/compte" className="underline">
          Devenir vendeur
        </Link>
      </p>
    );
  }

  return (
    <div className="flex flex-col gap-8">
      <h1 className="text-3xl font-semibold tracking-tight">Mon portefeuille</h1>

      {error && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          {error}
        </p>
      )}
      {confirmation && (
        <p role="status" className="text-sm text-emerald-700 dark:text-emerald-400">
          {confirmation}
        </p>
      )}
      {!wallet && !error && <p className="text-sm text-zinc-500">Chargement…</p>}

      {wallet && (
        <>
          <section className="flex flex-col gap-4 rounded-xl border border-black/[.08] p-5 dark:border-white/[.145]">
            <h2 className="text-lg font-semibold">Argent disponible</h2>
            <p className="text-4xl font-semibold tracking-tight">{currency.format(wallet.available)}</p>
            <button
              type="button"
              onClick={handlePayout}
              disabled={pending || wallet.available < MINIMUM_PAYOUT}
              className="w-fit rounded-full bg-foreground px-5 py-2 text-background disabled:opacity-50"
            >
              {pending ? "Virement en cours…" : "Virer vers mon RIB"}
            </button>
            <dl className="flex flex-wrap gap-x-10 gap-y-2 text-sm">
              <div>
                <dt className="text-zinc-600 dark:text-zinc-400">Gardé par Collector jusqu&apos;à la réception</dt>
                <dd className="font-medium">{currency.format(wallet.awaitingReception)}</dd>
              </div>
              <div>
                <dt className="text-zinc-600 dark:text-zinc-400">Versé, bientôt disponible</dt>
                <dd className="font-medium">{currency.format(wallet.pending)}</dd>
              </div>
              <div>
                <dt className="text-zinc-600 dark:text-zinc-400">Total gagné, hors frais de port et commission déduite</dt>
                <dd className="font-medium">{currency.format(wallet.totalEarned)}</dd>
              </div>
            </dl>
            <p className="text-sm text-zinc-600 dark:text-zinc-400">
              L&apos;argent d&apos;une vente arrive ici quand l&apos;acheteur confirme la réception. Selon sa carte, il peut rester quelques jours en attente. Le virement est possible à partir de 1 €. Pensez à le faire dans les 90 jours.
            </p>
          </section>

          <section className="flex flex-col gap-3">
            <h2 className="text-lg font-semibold">Mouvements</h2>
            <MovementList movements={movementsOf(wallet)} />
          </section>
        </>
      )}

      <PayoutSetup />
    </div>
  );
}
