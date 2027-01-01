"use client";

import { useState, type FormEvent } from "react";
import { Dialog } from "@/components/Dialog";
import type { Article } from "@/lib/api/catalog";

const currency: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });
const DISCOUNTS: readonly number[] = [5, 10, 15];
export const MIN_OFFER: number = 1;

/** Prix remisé, arrondi à l'euro quand l'article vaut au moins 20 €. */
export function discounted(price: number, percent: number): number {
  const amount: number = price * (1 - percent / 100);
  return price >= 20 ? Math.round(amount) : Math.round(amount * 100) / 100;
}

/** Choix d'un prix à proposer. `onSubmit` rejette avec le message à afficher si l'offre est refusée. */
export function OfferDialog({
  article,
  onSubmit,
  onClose,
}: Readonly<{ article: Article; onSubmit: (amount: number) => Promise<void>; onClose: () => void }>) {
  const [amount, setAmount] = useState<string>("");
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setError(null);
    setPending(true);
    try {
      await onSubmit(Number(amount));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Votre offre n'a pas été envoyée. Réessayez.");
      setPending(false);
    }
  }

  return (
    <Dialog title="Proposer un prix" busy={pending} onClose={onClose}>
      <form onSubmit={handleSubmit} className="flex flex-col gap-4">
        <p className="text-sm text-muted">
          {article.title}, affiché à {currency.format(article.price)}
        </p>
        <div role="group" aria-label="Prix suggérés" className="flex flex-wrap gap-2">
          {DISCOUNTS.map((percent: number) => ({ percent, price: discounted(article.price, percent) }))
            .filter(({ price }: { price: number }) => price >= MIN_OFFER && price < article.price)
            .map(({ percent, price }: { percent: number; price: number }) => (
              <button
                key={percent}
                type="button"
                aria-pressed={Number(amount) === price}
                onClick={() => setAmount(String(price))}
                className="chip"
              >
                {currency.format(price)} <span className="font-normal">(-{percent} %)</span>
              </button>
            ))}
        </div>
        <label className="label">
          Votre prix (€){" "}
          <input
            type="number"
            required
            min={MIN_OFFER}
            step="0.01"
            max={(article.price - 0.01).toFixed(2)}
            value={amount}
            onChange={(e) => setAmount(e.target.value)}
            className="field"
          />
        </label>
        <p className="text-xs text-muted">Hors frais de port. Une offre acceptée ne réserve pas l&apos;article : il reste à l&apos;acheter.</p>
        {error && (
          <p role="alert" className="alert">
            {error}
          </p>
        )}
        <div className="flex flex-wrap justify-end gap-3">
          <button type="button" disabled={pending} onClick={onClose} className="btn-quiet">
            Annuler
          </button>
          <button type="submit" disabled={pending} className="btn">
            {pending ? "Envoi…" : "Envoyer l'offre"}
          </button>
        </div>
      </form>
    </Dialog>
  );
}
