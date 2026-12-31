"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { BuyButton } from "@/components/BuyButton";
import type { Article } from "@/lib/api/catalog";
import type { Conversation } from "@/lib/api/chat";
import { answerOffer, getLatestOffer, makeOffer, type Offer } from "@/lib/api/offers";
import { useAuth } from "@/lib/auth-context";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

function describe(offer: Offer | null, otherName: string): string | null {
  if (!offer) return null;
  const amount: string = currency.format(offer.amount);
  if (offer.status === "Accepted") return `Prix accepté : ${amount}.`;
  if (offer.status === "Refused") return `L'offre de ${amount} a été refusée.`;
  if (offer.status !== "Pending") return null;
  return offer.mine ? `Vous avez proposé ${amount}. En attente d'une réponse.` : `${otherName} propose ${amount}.`;
}

/** Dans la conversation, tant que l'article est en vente : acheter, proposer un prix, ou répondre à une offre. */
export function OfferPanel({ article, conversation, isSeller }: Readonly<{ article: Article; conversation: Conversation; isSeller: boolean }>) {
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [offer, setOffer] = useState<Offer | null>(null);
  const [amount, setAmount] = useState<string>("");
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

  async function run(action: (token: string) => Promise<Offer>): Promise<void> {
    setError(null);
    setPending(true);
    latestAction.current++;
    try {
      setOffer(await action(await getToken()));
      setAmount("");
    } catch (err) {
      // L'offre a pu changer entre-temps : montrer la vraie.
      getToken()
        .then((token: string) => getLatestOffer(token, article.id, buyerId))
        .then(setOffer)
        .catch(() => undefined);
      setError(err instanceof Error ? err.message : "Une erreur est survenue. Réessayez.");
    } finally {
      setPending(false);
    }
  }

  function handleOffer(event: FormEvent<HTMLFormElement>): void {
    event.preventDefault();
    void run((token: string) => makeOffer(token, article.id, buyerId, Number(amount)));
  }

  const accepted: boolean = offer?.status === "Accepted";
  const toAnswer: Offer | null = offer?.status === "Pending" && !offer.mine ? offer : null;
  // Le vendeur ne peut que répondre à une offre reçue.
  const canPropose: boolean = !accepted && (!isSeller || offer !== null);
  const text: string | null = describe(offer, otherName);
  if (isSeller && !offer) return null;

  return (
    <section aria-label="Achat et offres" className="panel flex flex-col gap-4">
      {text && (
        <p role="status" className="font-semibold">
          {text}
        </p>
      )}
      {toAnswer && (
        <div className="flex flex-wrap gap-3">
          <button type="button" disabled={pending} onClick={() => run((token: string) => answerOffer(token, toAnswer.id, "accept"))} className="btn">
            Accepter
          </button>
          <button
            type="button"
            disabled={pending}
            onClick={() => run((token: string) => answerOffer(token, toAnswer.id, "refuse"))}
            className="btn-quiet"
          >
            Refuser
          </button>
        </div>
      )}
      {!isSeller && <BuyButton articleId={article.id} />}
      {canPropose && (
        <form onSubmit={handleOffer} aria-label="Offre de prix" className="flex flex-wrap items-end gap-3">
          <label className="label">
            {toAnswer || isSeller ? "Proposer un autre prix (€)" : "Proposer un prix (€)"}{" "}
            <input
              type="number"
              required
              min="1"
              step="0.01"
              max={(article.price - 0.01).toFixed(2)}
              value={amount}
              onChange={(e) => setAmount(e.target.value)}
              className="field"
            />
          </label>
          <button type="submit" disabled={pending} className="btn-quiet">
            Faire une offre
          </button>
        </form>
      )}
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
    </section>
  );
}
