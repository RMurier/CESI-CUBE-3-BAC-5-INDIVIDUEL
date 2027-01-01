"use client";

import { useState, type FormEvent } from "react";
import { changeDisplayName, changePassword, type SessionTokens } from "@/lib/api/account";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

type Feedback = { ok: boolean; text: string } | null;

function FeedbackLine({ feedback }: Readonly<{ feedback: Feedback }>) {
  const { t }: I18n = useI18n();
  if (!feedback) return null;
  return feedback.ok ? (
    <p role="status" className="text-sm font-semibold text-success">
      {t(feedback.text)}
    </p>
  ) : (
    <p role="alert" className="alert">
      {t(feedback.text)}
    </p>
  );
}

/** Nom affiché et mot de passe. */
export function ProfilePanel() {
  const { t }: I18n = useI18n();
  const { auth, getToken, updateSession }: ReturnType<typeof useAuth> = useAuth();
  const [name, setName] = useState<string>(auth?.displayName ?? "");
  const [current, setCurrent] = useState<string>("");
  const [next, setNext] = useState<string>("");
  const [pending, setPending] = useState<boolean>(false);
  const [nameFeedback, setNameFeedback] = useState<Feedback>(null);
  const [passwordFeedback, setPasswordFeedback] = useState<Feedback>(null);

  async function run(action: () => Promise<string>, show: (feedback: Feedback) => void): Promise<void> {
    show(null);
    setPending(true);
    try {
      show({ ok: true, text: await action() });
    } catch (err) {
      show({ ok: false, text: err instanceof Error ? err.message : "Une erreur est survenue. Réessayez." });
    } finally {
      setPending(false);
    }
  }

  function handleName(event: FormEvent<HTMLFormElement>): void {
    event.preventDefault();
    void run(async (): Promise<string> => {
      const displayName: string = await changeDisplayName(await getToken(), name);
      setName(displayName);
      // Le jeton en cours porte encore l'ancien nom.
      updateSession({ displayName, token: "" });
      return "Nom enregistré.";
    }, setNameFeedback);
  }

  function handlePassword(event: FormEvent<HTMLFormElement>): void {
    event.preventDefault();
    void run(async (): Promise<string> => {
      const tokens: SessionTokens = await changePassword(await getToken(), current, next);
      updateSession({ token: tokens.accessToken, refreshToken: tokens.refreshToken });
      setCurrent("");
      setNext("");
      return "Mot de passe changé. Vos autres appareils sont déconnectés.";
    }, setPasswordFeedback);
  }

  return (
    <section className="panel flex flex-col gap-5">
      <h2 className="subtitle">{t("Mon profil")}</h2>
      <form onSubmit={handleName} aria-label={t("Changer mon nom")} className="flex max-w-md flex-col gap-3">
        <label className="label">
          {t("Nom affiché")}{" "}
          <input required maxLength={128} value={name} onChange={(e) => setName(e.target.value)} className="field" />
        </label>
        <FeedbackLine feedback={nameFeedback} />
        <button type="submit" disabled={pending} className="btn-quiet">
          {t("Enregistrer")}
        </button>
      </form>

      <details className="border-t border-line pt-4">
        <summary className="cursor-pointer font-semibold">{t("Changer mon mot de passe")}</summary>
        <form onSubmit={handlePassword} aria-label={t("Changer mon mot de passe")} className="mt-3 flex max-w-md flex-col gap-3">
          <label className="label">
            {t("Mot de passe actuel")}{" "}
            <input
              type="password"
              required
              autoComplete="current-password"
              value={current}
              onChange={(e) => setCurrent(e.target.value)}
              className="field"
            />
          </label>
          <label className="label">
            {t("Nouveau mot de passe (8 caractères au moins)")}{" "}
            <input
              type="password"
              required
              minLength={8}
              autoComplete="new-password"
              value={next}
              onChange={(e) => setNext(e.target.value)}
              className="field"
            />
          </label>
          <FeedbackLine feedback={passwordFeedback} />
          <button type="submit" disabled={pending} className="btn-quiet">
            {t("Changer le mot de passe")}
          </button>
        </form>
      </details>
    </section>
  );
}
