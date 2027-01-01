"use client";

import { useEffect, useState, type FormEvent } from "react";
import { isDataResetEnabled, resetAllData } from "@/lib/api/admin";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

const CONFIRMATION: string = "SUPPRIMER";

/** Back-office, dev seulement : remet l'environnement à zéro. */
export function DataResetPanel() {
  const { t }: I18n = useI18n();
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [enabled, setEnabled] = useState<boolean>(false);
  const [typed, setTyped] = useState<string>("");
  const [pending, setPending] = useState<boolean>(false);
  const [done, setDone] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    isDataResetEnabled()
      .then(setEnabled)
      .catch(() => setEnabled(false));
  }, []);

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setError(null);
    setDone(null);
    setPending(true);
    try {
      const { deletedUsers }: { deletedUsers: number } = await resetAllData(await getToken(), typed);
      setTyped("");
      setDone(t("{0} compte(s) effacé(s). Le reste disparaît dans quelques secondes.", deletedUsers));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Les données n'ont pas été effacées.");
    } finally {
      setPending(false);
    }
  }

  if (!enabled) return null;
  return (
    <section className="panel flex flex-col gap-4">
      <h2 className="subtitle">{t("Tout effacer")}</h2>
      <p className="text-sm text-muted">
        {t("Efface les comptes, articles, photos, catégories, commandes, offres, notes, messages et notifications. Seuls les comptes admin restent. C'est définitif. Une personne encore connectée peut agir pendant 15 minutes au plus.")}
      </p>
      <form onSubmit={handleSubmit} aria-label={t("Tout effacer")} className="flex max-w-md flex-col gap-3">
        <label className="label">
          {t("Tapez {0} pour confirmer", CONFIRMATION)}{" "}
          <input required autoComplete="off" value={typed} onChange={(e) => setTyped(e.target.value)} className="field" />
        </label>
        <button type="submit" disabled={pending || typed !== CONFIRMATION} className="btn-quiet text-danger">
          {pending ? t("Effacement…") : t("Effacer toutes les données")}
        </button>
      </form>
      {done && (
        <p role="status" className="text-sm text-success">
          {done}
        </p>
      )}
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
    </section>
  );
}
