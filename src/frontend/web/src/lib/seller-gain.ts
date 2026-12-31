import { useEffect, useState } from "react";
import { getCommissionRate, listMyShops, type MyShop } from "./api/catalog";
import { useAuth } from "./auth-context";

/** Même calcul que Order.SellerAmount côté serveur : prix moins la commission sur article et port, arrondie au centime. */
export function sellerGain(price: number, shippingCost: number, rate: number): number {
  return Math.max(0, (Math.round(price * 100) - commissionCents(price, shippingCost, rate)) / 100);
}

export function commission(price: number, shippingCost: number, rate: number): number {
  return commissionCents(price, shippingCost, rate) / 100;
}

function commissionCents(price: number, shippingCost: number, rate: number): number {
  return Math.round(Number(((price + shippingCost) * 100 * rate).toFixed(4)));
}

/** Taux de commission ; null tant qu'il est inconnu, on n'annonce alors aucun montant. */
export function useCommissionRate(): number | null {
  const [rate, setRate] = useState<number | null>(null);
  useEffect(() => {
    getCommissionRate()
      .then(setRate)
      .catch(() => setRate(null));
  }, []);
  return rate;
}

/** Identifiants sous lesquels sont rangés les articles de l'utilisateur connecté, pour reconnaître ses propres articles. */
export function useMyShopIds(): ReadonlySet<string> {
  const { auth, getToken }: ReturnType<typeof useAuth> = useAuth();
  const userId: string | undefined = auth?.userId;
  const [owned, setOwned] = useState<{ userId: string; ids: ReadonlySet<string> } | null>(null);

  useEffect(() => {
    if (!userId) return;
    let active: boolean = true;
    getToken()
      .then(listMyShops)
      .then((shops: MyShop[]) => {
        if (active) setOwned({ userId, ids: new Set(shops.map((shop: MyShop) => shop.id)) });
      })
      .catch(() => undefined); // le gain est un complément : la page reste utilisable sans lui
    return () => {
      active = false;
    };
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [userId]);

  return owned && owned.userId === userId ? owned.ids : NO_SHOPS;
}

const NO_SHOPS: ReadonlySet<string> = new Set();
