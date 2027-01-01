"use client";

import Link from "next/link";
import { useI18n, type I18n } from "@/lib/i18n";

export function Footer() {
  const { t }: I18n = useI18n();
  return (
    <footer className="mt-auto border-t border-line text-sm text-muted">
      <div className="mx-auto flex max-w-7xl flex-wrap justify-between gap-x-6 gap-y-2 px-4 py-6 sm:px-6">
        <p>{t("Collector.shop, la vente d'objets de collection entre particuliers.")}</p>
        <nav aria-label={t("Informations légales")} className="flex gap-6">
          <Link href="/mentions-legales" className="hover:underline">
            {t("Mentions légales")}
          </Link>
          <Link href="/confidentialite" className="hover:underline">
            {t("Confidentialité")}
          </Link>
        </nav>
      </div>
    </footer>
  );
}
