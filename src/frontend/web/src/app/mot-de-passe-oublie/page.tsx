"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { AuthShell } from "@/components/AuthShell";
import { askPasswordReset } from "@/lib/api/account";
import { useI18n, type I18n } from "@/lib/i18n";

export default function ForgotPasswordPage() {
  const { t }: I18n = useI18n();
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
    <AuthShell title={t("Mot de passe oublié")}>
      {sent ? (
        <p role="status">
          {t("Si un compte existe avec cette adresse, un email vient de partir. Le lien est valable 15 minutes. Pensez à regarder dans les indésirables.")}
        </p>
      ) : (
        <form onSubmit={handleSubmit} className="flex flex-col gap-4">
          <label className="label">
            {t("Email")}{" "}
            <input type="email" required autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} className="field" />
          </label>
          {error && (
            <p role="alert" className="alert">
              {t(error)}
            </p>
          )}
          <button type="submit" disabled={pending} className="btn w-full">
            {pending ? t("Envoi…") : t("Recevoir un lien")}
          </button>
        </form>
      )}
      <Link href="/login" className="link w-fit text-sm">
        {t("Retour à la connexion")}
      </Link>
    </AuthShell>
  );
}
