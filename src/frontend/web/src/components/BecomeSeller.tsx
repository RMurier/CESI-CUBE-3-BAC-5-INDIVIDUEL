"use client";

import { useState } from "react";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

/** Un acheteur peut vendre après avoir activé son profil de vendeur particulier. */
export function BecomeSeller() {
  const { t }: I18n = useI18n();
  const { becomeSeller }: ReturnType<typeof useAuth> = useAuth();
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  async function handleClick(): Promise<void> {
    setError(null);
    setPending(true);
    try {
      await becomeSeller();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Impossible de devenir vendeur.");
      setPending(false);
    }
  }

  return (
    <section className="panel flex flex-col gap-3">
      <h2 className="subtitle">{t("Devenir vendeur")}</h2>
      <p className="text-sm text-muted">{t("Vendez vos objets en tant que particulier : photos, prix, et votre annonce est en ligne après contrôle.")}</p>
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
      <button type="button" onClick={handleClick} disabled={pending} className="btn">
        {pending ? t("En cours…") : t("Devenir vendeur")}
      </button>
    </section>
  );
}
