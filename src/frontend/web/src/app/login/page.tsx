"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import Link from "next/link";
import { AuthShell } from "@/components/AuthShell";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

export default function LoginPage() {
  const { t }: I18n = useI18n();
  const { login } = useAuth();
  const router = useRouter();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await login(email, password);
      router.push("/compte");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Connexion impossible.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthShell title={t("Connexion")}>

      <form onSubmit={handleSubmit} className="flex flex-col gap-4">
        <label className="label">
          {t("Email")}{" "}
          <input
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className="field"
          />
        </label>

        <label className="label">
          {t("Mot de passe")}{" "}
          <input
            type="password"
            required
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className="field"
          />
        </label>

        {error && <p className="alert">{t(error)}</p>}

        <button
          type="submit"
          disabled={submitting}
          className="btn w-full"
        >
          {submitting ? t("Connexion…") : t("Se connecter")}
        </button>
      </form>

      <Link href="/mot-de-passe-oublie" className="link w-fit text-sm">
        {t("Mot de passe oublié ?")}
      </Link>

      <p className="text-sm text-muted">
        {t("Pas encore de compte ?")}{" "}
        <Link href="/register" className="link">
          {t("S'inscrire")}
        </Link>
      </p>
    </AuthShell>
  );
}
