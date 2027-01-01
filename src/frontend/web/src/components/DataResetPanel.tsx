"use client";

import { useEffect, useState, type FormEvent } from "react";
import { isDataResetEnabled, resetAllData } from "@/lib/api/admin";
import { useAuth } from "@/lib/auth-context";

const CONFIRMATION: string = "SUPPRIMER";

/** Back-office, dev seulement : remet l'environnement à zéro. */
export function DataResetPanel() {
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
      setDone(`${deletedUsers} compte(s) effacé(s). Le reste disparaît dans quelques secondes.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Les données n'ont pas été effacées.");
    } finally {
      setPending(false);
    }
  }

  if (!enabled) return null;
  return (
    <section className="panel flex flex-col gap-4">
      <h2 className="subtitle">Tout effacer</h2>
      <p className="text-sm text-muted">
        Efface les comptes, articles, photos, catégories, commandes, offres, notes, messages et notifications. Seuls les comptes admin
        restent. C&apos;est définitif. Une personne encore connectée peut agir pendant 15 minutes au plus.
      </p>
      <form onSubmit={handleSubmit} aria-label="Tout effacer" className="flex max-w-md flex-col gap-3">
        <label className="label">
          Tapez {CONFIRMATION} pour confirmer{" "}
          <input required autoComplete="off" value={typed} onChange={(e) => setTyped(e.target.value)} className="field" />
        </label>
        <button type="submit" disabled={pending || typed !== CONFIRMATION} className="btn-quiet text-danger">
          {pending ? "Effacement…" : "Effacer toutes les données"}
        </button>
      </form>
      {done && (
        <p role="status" className="text-sm text-success">
          {done}
        </p>
      )}
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
    </section>
  );
}
