"use client";

import Link from "next/link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { AuthShell } from "@/components/AuthShell";
import { resetPassword } from "@/lib/api/account";

export default function NewPasswordPage() {
  const resetToken = useRef<string>("");
  const [password, setPassword] = useState<string>("");
  const [done, setDone] = useState<boolean>(false);
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  // Le jeton arrive après le # et quitte aussitôt la barre d'adresse : ni historique, ni rapport d'erreur ne le gardent.
  useEffect(() => {
    if (!window.location.hash) return;
    resetToken.current = window.location.hash.slice(1);
    window.history.replaceState(window.history.state, "", window.location.pathname);
  }, []);

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setError(null);
    setPending(true);
    try {
      await resetPassword(resetToken.current, password);
      setDone(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Impossible de changer le mot de passe.");
    } finally {
      setPending(false);
    }
  }

  return (
    <AuthShell title="Nouveau mot de passe">
      {done ? (
        <>
          <p role="status">Votre mot de passe est changé. Vos appareils ont été déconnectés.</p>
          <Link href="/login" className="btn w-full text-center">
            Se connecter
          </Link>
        </>
      ) : (
        <>
          <form onSubmit={handleSubmit} className="flex flex-col gap-4">
            <label className="label">
              Nouveau mot de passe (8 caractères au moins){" "}
              <input
                type="password"
                required
                minLength={8}
                autoComplete="new-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                className="field"
              />
            </label>
            {error && (
              <p role="alert" className="alert">
                {error}
              </p>
            )}
            <button type="submit" disabled={pending} className="btn w-full">
              {pending ? "Enregistrement…" : "Changer mon mot de passe"}
            </button>
          </form>
          <Link href="/mot-de-passe-oublie" className="link w-fit text-sm">
            Demander un nouveau lien
          </Link>
        </>
      )}
    </AuthShell>
  );
}
