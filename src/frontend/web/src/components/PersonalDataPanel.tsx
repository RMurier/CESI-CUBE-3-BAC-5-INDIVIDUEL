"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { deleteMyAccount, exportMyData } from "@/lib/api/personal-data";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

function download(data: Record<string, unknown>): void {
  const url: string = URL.createObjectURL(new Blob([JSON.stringify(data, null, 2)], { type: "application/json" }));
  const link: HTMLAnchorElement = document.createElement("a");
  link.href = url;
  link.download = "mes-donnees-collector.json";
  link.click();
  URL.revokeObjectURL(url);
}

/** Droits RGPD : obtenir une copie de ses données, supprimer son compte. */
export function PersonalDataPanel() {
  const { t }: I18n = useI18n();
  const { getToken, logout }: ReturnType<typeof useAuth> = useAuth();
  const [exporting, setExporting] = useState<boolean>(false);
  const [exportError, setExportError] = useState<string | null>(null);
  const [password, setPassword] = useState<string>("");
  const [deleting, setDeleting] = useState<boolean>(false);
  const [deleteError, setDeleteError] = useState<string | null>(null);

  async function handleExport(): Promise<void> {
    setExportError(null);
    setExporting(true);
    try {
      download(await exportMyData(await getToken()));
    } catch (err) {
      setExportError(err instanceof Error ? err.message : "Impossible de rassembler vos données.");
    } finally {
      setExporting(false);
    }
  }

  async function handleDelete(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    if (!window.confirm(t("Supprimer définitivement votre compte ? Vos articles et vos messages seront effacés."))) return;
    setDeleteError(null);
    setDeleting(true);
    try {
      await deleteMyAccount(await getToken(), password);
      window.alert("Votre compte est supprimé.");
      logout(); // la page renvoie alors vers la connexion
    } catch (err) {
      setDeleteError(err instanceof Error ? err.message : "Impossible de supprimer votre compte.");
      setDeleting(false);
    }
  }

  return (
    <section className="panel flex flex-col gap-5">
      <div className="flex flex-col gap-2">
        <h2 className="subtitle">{t("Mes données personnelles")}</h2>
        <p className="text-sm text-muted">
          {t("Ce que nous gardons et pourquoi :")}{" "}
          <Link href="/confidentialite" className="link">
            {t("politique de confidentialité")}
          </Link>
          .
        </p>
      </div>

      <div className="flex flex-col gap-2">
        <button type="button" onClick={handleExport} disabled={exporting} className="btn-quiet">
          {exporting ? t("Préparation…") : t("Télécharger mes données")}
        </button>
        {exportError && (
          <p role="alert" className="alert">
            {t(exportError)}
          </p>
        )}
      </div>

      <details className="border-t border-line pt-4">
        <summary className="cursor-pointer font-semibold">{t("Supprimer mon compte")}</summary>
        <form onSubmit={handleDelete} aria-label={t("Supprimer mon compte")} className="mt-3 flex max-w-md flex-col gap-3">
          <p className="text-sm text-muted">
            {t("C'est définitif. Terminez d'abord vos commandes et virez l'argent de votre portefeuille.")}
          </p>
          <label className="label">
            {t("Votre mot de passe")}{" "}
            <input
              type="password"
              required
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="field"
            />
          </label>
          {deleteError && (
            <p role="alert" className="alert">
              {t(deleteError)}
            </p>
          )}
          <button type="submit" disabled={deleting} className="btn-quiet text-danger">
            {deleting ? t("Suppression…") : t("Supprimer définitivement")}
          </button>
        </form>
      </details>
    </section>
  );
}
