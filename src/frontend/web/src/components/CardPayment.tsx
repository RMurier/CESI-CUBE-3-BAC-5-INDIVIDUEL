"use client";

import type {
  Stripe,
  StripeCheckoutConfirmResult,
  StripeCheckoutElementsSdk,
  StripeCheckoutLoadActionsResult,
  StripeCheckoutLoadActionsSuccess,
  StripePaymentElement,
} from "@stripe/stripe-js";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { getOrderPayment, type OrderPayment } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";
import { getStripe } from "@/lib/stripe";

const FALLBACK_ERROR = "Le paiement n'a pas abouti. Vérifiez votre carte ou essayez-en une autre.";

/** Paiement par carte dans la page de commande. onPaid est aussi appelé si la commande est déjà réglée ; rien ne s'affiche pour le vendeur. */
export function CardPayment({ orderId, onPaid }: Readonly<{ orderId: string; onPaid: () => void }>) {
  const { getToken } = useAuth();
  const container = useRef<HTMLDivElement>(null);
  const [actions, setActions] = useState<StripeCheckoutLoadActionsSuccess | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [hidden, setHidden] = useState<boolean>(false);
  const [testMode, setTestMode] = useState<boolean>(false);
  const [paying, setPaying] = useState<boolean>(false);

  useEffect(() => {
    let cancelled: boolean = false;
    let unmount: (() => void) | undefined;

    async function show(): Promise<void> {
      const payment: OrderPayment | null = await getOrderPayment(await getToken(), orderId);
      if (cancelled) return;
      if (!payment) {
        setHidden(true);
        return;
      }
      if (payment.paid) {
        onPaid();
        return;
      }
      if (!payment.clientSecret) throw new Error("Le délai de paiement est dépassé. Retournez sur l'article pour recommencer.");

      setTestMode(payment.publishableKey.startsWith("pk_test_"));
      const stripe: Stripe = await getStripe(payment.publishableKey);
      if (cancelled || !container.current) return;
      const dark: boolean = window.matchMedia?.("(prefers-color-scheme: dark)").matches ?? false;
      const checkout: StripeCheckoutElementsSdk = stripe.initCheckoutElementsSdk({
        clientSecret: payment.clientSecret,
        elementsOptions: {
          appearance: {
            theme: dark ? "night" : "stripe",
            variables: {
              fontFamily: "Arial, Helvetica, sans-serif",
              borderRadius: "8px",
              colorPrimary: dark ? "#ededed" : "#171717",
              colorBackground: dark ? "#0a0a0a" : "#ffffff",
              colorText: dark ? "#ededed" : "#171717",
            },
          },
        },
      });
      const element: StripePaymentElement = checkout.createPaymentElement({ wallets: { applePay: "never", googlePay: "never" } });
      element.mount(container.current);
      unmount = () => element.destroy();

      const loaded: StripeCheckoutLoadActionsResult = await checkout.loadActions();
      if (cancelled) return;
      if (loaded.type === "error") throw new Error(loaded.error.message);
      setActions(loaded.actions);
    }

    show().catch((err: Error) => !cancelled && setError(err.message));
    return () => {
      cancelled = true;
      unmount?.();
    };
    // getToken et onPaid changent à chaque rendu du parent : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [orderId]);

  async function handlePay(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!actions) return;
    setError(null);
    setPaying(true);
    try {
      // "if_required" : la validation 3D Secure de la banque s'ouvre dans la page, sans la quitter.
      const result: StripeCheckoutConfirmResult = await actions.confirm({ redirect: "if_required" });
      if (result.type === "success") {
        onPaid();
        return;
      }
      setError(result.error.message || FALLBACK_ERROR);
    } catch {
      setError(FALLBACK_ERROR);
    }
    setPaying(false);
  }

  if (hidden) return null;

  return (
    <form
      onSubmit={handlePay}
      aria-label="Paiement par carte"
      className="flex max-w-md flex-col gap-4 rounded-xl border border-black/[.08] p-5 dark:border-white/[.145]"
    >
      <h2 className="text-lg font-semibold">Payer par carte</h2>
      {testMode && (
        <p className="rounded-lg bg-amber-50 p-3 text-sm text-amber-900 dark:bg-amber-950 dark:text-amber-100">
          Paiement de test, aucun argent réel. Carte 4000 0000 0000 0077 : le vendeur reçoit son argent dès la réception. Date
          future et code au choix.
        </p>
      )}
      <div ref={container} />
      {!actions && !error && <p className="text-sm text-zinc-500">Chargement du paiement…</p>}
      {error && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          {error}
        </p>
      )}
      <button
        type="submit"
        disabled={!actions || paying}
        className="rounded-full bg-foreground px-5 py-2 text-background disabled:opacity-50"
      >
        {paying ? "Paiement en cours…" : "Payer"}
      </button>
      <p className="text-xs text-zinc-600 dark:text-zinc-400">
        L&apos;article vous est réservé 30 minutes. Collector ne voit ni ne conserve votre numéro de carte.
      </p>
    </form>
  );
}
