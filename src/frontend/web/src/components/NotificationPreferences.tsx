"use client";

import { useEffect, useState, type FormEvent } from "react";
import {
  getPreferences,
  savePreferences,
  type EmailFrequency,
  type NotificationPreferences as Preferences,
  type NotificationTopic,
  type TopicPreference,
} from "@/lib/api/notification";
import { useAuth } from "@/lib/auth-context";

const TOPICS: readonly { key: NotificationTopic; title: string; detail: string }[] = [
  { key: "interests", title: "Centres d'intérêt", detail: "Nouvel article ou changement de prix." },
  { key: "offers", title: "Offres de prix", detail: "Offre reçue, acceptée ou refusée." },
];
const FREQUENCIES: readonly { value: EmailFrequency; label: string }[] = [
  { value: "Immediate", label: "Tout de suite" },
  { value: "Daily", label: "Un résumé par jour" },
  { value: "Never", label: "Jamais" },
];

/** Pour chaque sujet : sur le site ou non, et email tout de suite, une fois par jour ou jamais. */
export function NotificationPreferences() {
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [preferences, setPreferences] = useState<Preferences | null>(null);
  const [pending, setPending] = useState<boolean>(false);
  const [saved, setSaved] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getToken()
      .then(getPreferences)
      .then(setPreferences)
      .catch((err: Error) => setError(err.message));
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  function change(topic: NotificationTopic, changes: Partial<TopicPreference>): void {
    setSaved(false);
    setPreferences((current: Preferences | null) => current && { ...current, [topic]: { ...current[topic], ...changes } });
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    if (!preferences) return;
    setError(null);
    setSaved(false);
    setPending(true);
    try {
      await savePreferences(await getToken(), preferences);
      setSaved(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Vos choix n'ont pas été enregistrés. Réessayez.");
    } finally {
      setPending(false);
    }
  }

  return (
    <section aria-labelledby="mes-choix" className="panel flex flex-col gap-4">
      <h2 id="mes-choix" className="subtitle">
        Comment vous prévenir
      </h2>
      {preferences && (
        <form onSubmit={handleSubmit} className="flex flex-col gap-5">
          {TOPICS.map(({ key, title, detail }: { key: NotificationTopic; title: string; detail: string }) => (
            <fieldset key={key} className="flex flex-wrap items-end gap-x-6 gap-y-3 border-b border-line pb-5">
              <legend className="font-semibold">{title}</legend>
              <p className="w-full text-sm text-muted">{detail}</p>
              <label className="label">
                Par email{" "}
                <select
                  value={preferences[key].email}
                  onChange={(e) => change(key, { email: e.target.value as EmailFrequency })}
                  className="field"
                >
                  {FREQUENCIES.map(({ value, label }: { value: EmailFrequency; label: string }) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>
              <label className="flex min-h-11 items-center gap-2 text-sm font-medium">
                <input
                  type="checkbox"
                  checked={preferences[key].onSite}
                  onChange={(e) => change(key, { onSite: e.target.checked })}
                  className="size-5 accent-brand"
                />
                Sur le site
              </label>
            </fieldset>
          ))}
          <p className="text-sm text-muted">Les emails sur vos commandes et la sécurité de votre compte partent toujours.</p>
          <button type="submit" disabled={pending} className="btn">
            {pending ? "Enregistrement…" : "Enregistrer mes choix"}
          </button>
        </form>
      )}
      {saved && (
        <p role="status" className="success">
          Vos choix sont enregistrés.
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
