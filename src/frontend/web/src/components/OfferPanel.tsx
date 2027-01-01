"use client";

import { useEffect, useRef, useState } from "react";
import { BuyButton } from "@/components/BuyButton";
import { MIN_OFFER, OfferDialog } from "@/components/OfferDialog";
import type { Article } from "@/lib/api/catalog";
import type { Conversation } from "@/lib/api/chat";
import { answerOffer, getLatestOffer, makeOffer, type Offer } from "@/lib/api/offers";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";
import { translateName } from "@/lib/i18n/translate";

const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };

function describe(offer: Offer | null, otherName: string, { t, locale }: I18n): string | null {
  if (!offer) return null;
  const amount: string = new Intl.NumberFormat(locale, CURRENCY).format(offer.amount);
  if (offer.status === "Accepted") return t("Prix accepté : {0}.", amount);
  if (offer.status === "Refused") return t("L'offre de {0} a été refusée.", amount);
  if (offer.status !== "Pending") return null;
  return offer.mine ? t("Vous avez proposé {0}. En attente d'une réponse.", amount) : t("{0} propose {1}.", translateName(t, otherName), amount);
}

/** À la fin du fil, tant que l'article est en vente : acheter, proposer un prix, ou répondre à une offre. */
export function OfferPanel({ article, conversation, isSeller }: Readonly<{ article: Article; conversation: Conversation; isSeller: boolean }>) {
  const i18n: I18n = useI18n();
  const { t, locale }: I18n = i18n;
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [offer, setOffer] = useState<Offer | null>(null);
  const [proposing, setProposing] = useState<boolean>(false);
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const latestAction = useRef<number>(0);
  const { buyerId, otherName }: Conversation = conversation;

  // Relu à chaque mise à jour du fil : une offre y ajoute toujours une ligne.
  useEffect(() => {
    let active: boolean = true;
    const action: number = latestAction.current;
    getToken()
      .then((token: string) => getLatestOffer(token, article.id, buyerId))
      .then((loaded: Offer | null) => {
        // Une lecture lancée avant un clic ne doit pas effacer son résultat.
        if (active && action === latestAction.current) setOffer(loaded);
      })
      .catch(() => undefined); // l'achat et les messages restent possibles
    return () => {
      active = false;
    };
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [article.id, buyerId, conversation]);

  /** Renvoie le message d'erreur, ou null si tout s'est bien passé. */
  async function run(action: (token: string) => Promise<Offer>): Promise<string | null> {
    setError(null);
    setPending(true);
    latestAction.current++;
    try {
      setOffer(await action(await getToken()));
      return null;
    } catch (err) {
      // L'offre a pu changer entre-temps : montrer la vraie.
      getToken()
        .then((token: string) => getLatestOffer(token, article.id, buyerId))
        .then(setOffer)
        .catch(() => undefined);
      return err instanceof Error ? err.message : "Une erreur est survenue. Réessayez.";
    } finally {
      setPending(false);
    }
  }

  async function answer(offerId: string, choice: "accept" | "refuse"): Promise<void> {
    setError(await run((token: string) => answerOffer(token, offerId, choice)));
  }

  async function propose(amount: number): Promise<void> {
    const failure: string | null = await run((token: string) => makeOffer(token, article.id, buyerId, amount));
    if (failure) throw new Error(failure);
    setProposing(false);
  }

  const accepted: boolean = offer?.status === "Accepted";
  const toAnswer: Offer | null = offer?.status === "Pending" && !offer.mine ? offer : null;
  // Le vendeur ne peut que répondre à une offre reçue.
  const canPropose: boolean = !accepted && article.price > MIN_OFFER && (!isSeller || offer !== null);
  const text: string | null = describe(offer, otherName, i18n);
  if (isSeller && !offer) return null;

  return (
    <section aria-label={t("Achat et offres")} className="panel flex flex-col gap-4">
      {text && (
        <p role="status" className="font-semibold">
          {text}
        </p>
      )}
      <div className="flex flex-wrap gap-3">
        {toAnswer && (
          <>
            <button type="button" disabled={pending} onClick={() => answer(toAnswer.id, "accept")} className="btn">
              {t("Accepter")}
            </button>
            <button type="button" disabled={pending} onClick={() => answer(toAnswer.id, "refuse")} className="btn-quiet">
              {t("Refuser")}
            </button>
          </>
        )}
        {!isSeller && !toAnswer && (
          <BuyButton
            articleId={article.id}
            label={accepted && offer ? t("Acheter à {0}", currency.format(Math.min(offer.amount, article.price))) : undefined}
          />
        )}
        {canPropose && (
          <button type="button" disabled={pending} onClick={() => setProposing(true)} className="btn-quiet">
            {offer ? t("Proposer un autre prix") : t("Faire une offre")}
          </button>
        )}
      </div>
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
      {proposing && canPropose && <OfferDialog article={article} onSubmit={propose} onClose={() => setProposing(false)} />}
    </section>
  );
}
