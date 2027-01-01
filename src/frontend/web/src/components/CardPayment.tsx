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
import { useI18n, type I18n } from "@/lib/i18n";

const FALLBACK_ERROR = "Le paiement n'a pas abouti. Vérifiez votre carte ou essayez-en une autre.";

/** Paiement par carte dans la page de commande. onPaid est aussi appelé si la commande est déjà réglée ; rien ne s'affiche pour le vendeur. */
export function CardPayment({ orderId, onPaid }: Readonly<{ orderId: string; onPaid: () => void }>) {
  const { t }: I18n = useI18n();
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
              fontFamily: "Helvetica Neue, Arial, sans-serif",
              borderRadius: "8px",
              colorPrimary: dark ? "#93a6ff" : "#1f3fd6",
              colorBackground: dark ? "#121118" : "#ffffff",
              colorText: dark ? "#f2f1f7" : "#17161c",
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
      aria-label={t("Paiement par carte")}
      className="flex max-w-md flex-col gap-4 panel"
    >
      <h2 className="subtitle">{t("Payer par carte")}</h2>
      {testMode && (
        <p className="rounded-lg bg-warning-soft px-4 py-3 text-sm text-warning">
          {t("Paiement de test, aucun argent réel. Carte 4000 0000 0000 0077 : le vendeur reçoit son argent dès la réception. Date future et code au choix.")}
        </p>
      )}
      <div ref={container} />
      {!actions && !error && <p className="text-sm text-muted">{t("Chargement du paiement…")}</p>}
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
      <button
        type="submit"
        disabled={!actions || paying}
        className="btn"
      >
        {paying ? t("Paiement en cours…") : t("Payer")}
      </button>
      <p className="text-xs text-muted">
        {t("L'article vous est réservé 30 minutes. Collector ne voit ni ne conserve votre numéro de carte.")}
      </p>
    </form>
  );
}
