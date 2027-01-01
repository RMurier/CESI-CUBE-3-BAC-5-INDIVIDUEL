"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { BecomeSeller } from "@/components/BecomeSeller";
import { ProfilePanel } from "@/components/ProfilePanel";
import { Rating } from "@/components/Rating";
import type { Reputation } from "@/lib/api/catalog";
import { getMyReputation } from "@/lib/api/orders";
import { PersonalDataPanel } from "@/components/PersonalDataPanel";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

export default function AccountPage() {
  const { t }: I18n = useI18n();
  const { auth, loading, getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  const [reputation, setReputation] = useState<Reputation | null>(null);
  const loggedIn: boolean = auth !== null;
  useEffect(() => {
    if (!loggedIn) return;
    getToken()
      .then(getMyReputation)
      .then(setReputation)
      .catch(() => setReputation(null)); // complément : le compte reste utilisable sans la note
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [loggedIn]);

  if (loading || !auth) return <p className="text-sm text-muted">{t("Chargement…")}</p>;

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <div>
        <h1 className="title">{t("Mon compte")}</h1>
        <p className="mt-2 text-sm text-muted">
          {auth.displayName} ({auth.email})
        </p>
        {reputation && (
          <p className="mt-1">
            <Rating reputation={reputation} />
          </p>
        )}
      </div>

      {auth.roles.includes("Seller") ? (
        <section className="panel flex flex-col gap-3">
          <h2 className="subtitle">{t("Mes ventes")}</h2>
          <p className="text-sm text-muted">{t("Vos articles, vos gains et votre RIB.")}</p>
          <div className="flex flex-wrap gap-3">
            <Link href="/mes-articles" className="btn">
              {t("Mes articles")}
            </Link>
            <Link href="/portefeuille" className="btn-quiet">
              {t("Mon portefeuille")}
            </Link>
          </div>
        </section>
      ) : (
        <BecomeSeller />
      )}

      <ProfilePanel />
      <PersonalDataPanel />
    </div>
  );
}
