"use client";

import { useEffect, useState } from "react";
import { Rating } from "@/components/Rating";
import { getReview, rateOrder, type Order, type OrderReview } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";

const STARS: readonly number[] = [1, 2, 3, 4, 5];

/** Réputation de l'autre personne et, une fois le colis reçu, la note à lui donner. */
export function RateOrder({ order, isSeller }: Readonly<{ order: Order; isSeller: boolean }>) {
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [review, setReview] = useState<OrderReview | null>(null);
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const who: string = isSeller ? "l'acheteur" : "le vendeur";

  useEffect(() => {
    let active: boolean = true;
    getToken()
      .then((token: string) => getReview(token, order.id))
      .then((loaded: OrderReview) => active && setReview(loaded))
      .catch(() => undefined); // complément : la commande reste utilisable sans la note
    return () => {
      active = false;
    };
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [order.id]);

  async function handleRate(rating: number): Promise<void> {
    setError(null);
    setPending(true);
    try {
      setReview(await rateOrder(await getToken(), order.id, rating));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Votre note n'a pas été enregistrée. Réessayez.");
    } finally {
      setPending(false);
    }
  }

  if (!review) return null;
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm">
        {isSeller ? "Acheteur" : "Vendeur"} : <Rating reputation={review.other} />
      </p>
      {order.status === "Received" &&
        (review.mine === null ? (
          <div role="group" aria-label={`Noter ${who}`} className="flex flex-wrap items-center gap-2">
            <span className="font-semibold">Notez {who}</span>
            {STARS.map((star: number) => (
              <button key={star} type="button" disabled={pending} onClick={() => handleRate(star)} aria-label={`${star} sur 5`} className="chip">
                {star} <span aria-hidden="true">★</span>
              </button>
            ))}
          </div>
        ) : (
          <p role="status" className="text-sm">
            Vous avez donné {review.mine}/5. Merci !
          </p>
        ))}
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
    </div>
  );
}
