"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import Link from "next/link";
import { AuthShell } from "@/components/AuthShell";
import { useAuth } from "@/lib/auth-context";

export default function RegisterPage() {
  const { register } = useAuth();
  const router = useRouter();
  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await register(email, password, displayName);
      router.push("/compte");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Inscription impossible.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthShell title="Inscription">
      <p className="text-sm text-muted">
        Tout compte est acheteur par défaut. Vous pourrez devenir vendeur ensuite depuis votre espace.
      </p>

      <form onSubmit={handleSubmit} className="flex flex-col gap-4">
        <label className="label">
          Nom affiché{" "}
          <input
            required
            value={displayName}
            onChange={(e) => setDisplayName(e.target.value)}
            className="field"
          />
        </label>

        <label className="label">
          Email{" "}
          <input
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className="field"
          />
        </label>

        <label className="label">
          Mot de passe{" "}
          <input
            type="password"
            required
            minLength={8}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className="field"
          />
        </label>

        {error && <p className="alert">{error}</p>}

        <p className="text-sm text-muted">
          Votre email sert à votre compte et au suivi de vos commandes. Détails dans la{" "}
          <Link href="/confidentialite" className="link">
            politique de confidentialité
          </Link>
          .
        </p>

        <button
          type="submit"
          disabled={submitting}
          className="btn w-full"
        >
          {submitting ? "Inscription…" : "S'inscrire"}
        </button>
      </form>

      <p className="text-sm text-muted">
        Déjà inscrit ?{" "}
        <Link href="/login" className="link">
          Se connecter
        </Link>
      </p>
    </AuthShell>
  );
}
