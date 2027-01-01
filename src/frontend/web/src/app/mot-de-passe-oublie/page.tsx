"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { AuthShell } from "@/components/AuthShell";
import { askPasswordReset } from "@/lib/api/account";

export default function ForgotPasswordPage() {
  const [email, setEmail] = useState<string>("");
  const [sent, setSent] = useState<boolean>(false);
  const [pending, setPending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setError(null);
    setPending(true);
    try {
      await askPasswordReset(email);
      setSent(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Impossible d'envoyer l'email.");
    } finally {
      setPending(false);
    }
  }

  return (
    <AuthShell title="Mot de passe oublié">
      {sent ? (
        <p role="status">
          Si un compte existe avec cette adresse, un email vient de partir. Le lien est valable 15 minutes. Pensez à regarder dans les
          indésirables.
        </p>
      ) : (
        <form onSubmit={handleSubmit} className="flex flex-col gap-4">
          <label className="label">
            Email{" "}
            <input type="email" required autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} className="field" />
          </label>
          {error && (
            <p role="alert" className="alert">
              {error}
            </p>
          )}
          <button type="submit" disabled={pending} className="btn w-full">
            {pending ? "Envoi…" : "Recevoir un lien"}
          </button>
        </form>
      )}
      <Link href="/login" className="link w-fit text-sm">
        Retour à la connexion
      </Link>
    </AuthShell>
  );
}
