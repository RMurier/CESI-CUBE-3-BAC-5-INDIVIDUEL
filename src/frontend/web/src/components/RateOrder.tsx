"use client";

import { useEffect, useState } from "react";
import { Rating } from "@/components/Rating";
import { getReview, rateOrder, type Order, type OrderReview } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

const STARS: readonly number[] = [1, 2, 3, 4, 5];

/** Réputation de l'autre personne et, une fois le colis reçu, la note à lui donner. */
export function RateOrder({ order, isSeller }: Readonly<{ order: Order; isSeller: boolean }>) {
  const { t }: I18n = useI18n();
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [review, setReview] = useState<OrderReview | null>(null);
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const who: string = isSeller ? t("l'acheteur") : t("le vendeur");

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
        {isSeller ? t("Acheteur :") : t("Vendeur :")} <Rating reputation={review.other} />
      </p>
      {order.status === "Received" &&
        (review.mine === null ? (
          <div role="group" aria-label={t("Noter {0}", who)} className="flex flex-wrap items-center gap-2">
            <span className="font-semibold">{t("Notez {0}", who)}</span>
            {STARS.map((star: number) => (
              <button key={star} type="button" disabled={pending} onClick={() => handleRate(star)} aria-label={t("{0} sur 5", star)} className="chip">
                {star} <span aria-hidden="true">★</span>
              </button>
            ))}
          </div>
        ) : (
          <p role="status" className="text-sm">
            {t("Vous avez donné {0}/5. Merci !", review.mine)}
          </p>
        ))}
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
    </div>
  );
}
