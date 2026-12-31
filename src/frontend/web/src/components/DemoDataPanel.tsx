"use client";

import { useState, type FormEvent } from "react";
import { useAuth } from "@/lib/auth-context";
import { createDemoData } from "@/lib/demo-data";

type Outcome = { ok: boolean; message: string };

function outcomeOf(notReady: number): Outcome {
  return notReady === 0
    ? { ok: true, message: "Terminé. Les articles passent en ligne après le contrôle automatique, en quelques secondes." }
    : {
        ok: false,
        message: `Données créées, mais ${notReady} vendeur(s) ne peuvent pas encore vendre. La raison est indiquée ci-dessus.`,
      };
}

/** Back-office, environnements de test uniquement : crée catégories, comptes, boutiques et articles. */
export function DemoDataPanel() {
  const { auth, getToken } = useAuth();
  const [running, setRunning] = useState<boolean>(false);
  const [steps, setSteps] = useState<string[]>([]);
  const [outcome, setOutcome] = useState<Outcome | null>(null);

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    if (!auth || running) return;
    const password: string = String(new FormData(event.currentTarget).get("password"));
    setRunning(true);
    setSteps([]);
    setOutcome(null);
    try {
      const notReady: number = await createDemoData({
        adminToken: await getToken(),
        adminEmail: auth.email,
        password,
        onProgress: (message: string) => setSteps((previous: string[]) => [...previous, message]),
      });
      setOutcome(outcomeOf(notReady));
    } catch (err) {
      const reason: string = err instanceof Error ? err.message : "erreur inconnue";
      setOutcome({ ok: false, message: `Arrêt : ${reason}` });
    } finally {
      setRunning(false);
    }
  }

  return (
    <section className="flex flex-col gap-4 rounded-xl border border-black/[.08] p-5 dark:border-white/[.145]">
      <h2 className="text-lg font-semibold">Données de démonstration</h2>
      <p className="text-sm text-zinc-600 dark:text-zinc-400">
        Crée des catégories, un acheteur, des vendeurs avec un RIB de test, leurs boutiques et des articles avec photos.
        Ce qui existe déjà est gardé : vous pouvez relancer. Les comptes utilisent des variantes de votre adresse email (+vendeur1, +acheteur) :
        vous recevrez leurs mails de confirmation.
      </p>
      <form onSubmit={handleSubmit} aria-label="Données de démonstration" className="flex max-w-md flex-col gap-3">
        <label className="flex flex-col gap-1 text-sm">
          Mot de passe des comptes de démo{" "}
          <input
            required
            minLength={8}
            type="text"
            name="password"
            autoComplete="off"
            className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
          />
        </label>
        <button type="submit" disabled={running} className="w-fit rounded-full bg-foreground px-5 py-2 text-background disabled:opacity-50">
          {running ? "Création en cours…" : "Créer les données"}
        </button>
      </form>
      {running && <p className="text-sm">Quelques minutes : gardez cette page ouverte.</p>}
      {steps.length > 0 && (
        <ol aria-live="polite" aria-label="Avancement" className="flex list-none flex-col gap-1 text-sm text-zinc-600 dark:text-zinc-400">
          {steps.map((step: string, index: number) => (
            <li key={`${index}-${step}`}>{step}</li>
          ))}
        </ol>
      )}
      {outcome && (
        <p
          role={outcome.ok ? "status" : "alert"}
          className={`text-sm ${outcome.ok ? "text-emerald-700 dark:text-emerald-400" : "text-red-600 dark:text-red-400"}`}
        >
          {outcome.message}
        </p>
      )}
    </section>
  );
}
