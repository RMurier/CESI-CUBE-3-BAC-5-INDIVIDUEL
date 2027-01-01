"use client";

import Link from "next/link";
import { useI18n, type I18n } from "@/lib/i18n";

export function LegalNotice() {
  const { t }: I18n = useI18n();
  return (
    <article className="mx-auto flex w-full max-w-3xl flex-col gap-8">
      <h1 className="title">{t("Mentions légales")}</h1>
      <section className="flex flex-col gap-3">
        <h2 className="subtitle">{t("Éditeur")}</h2>
        <p>{t("Collector.shop est édité par un particulier.")}</p>
        <p>
          {t("Contact :")}{" "}
          <a href="mailto:contact@romainmurier.com" className="link">
            contact@romainmurier.com
          </a>
        </p>
      </section>
      <section className="flex flex-col gap-3">
        <h2 className="subtitle">{t("Hébergeur")}</h2>
        <p>{t("Hostinger International Ltd., 61 Lordou Vironos Street, 6023 Larnaca, Chypre.")}</p>
        <p>
          <a href="https://www.hostinger.com" className="link">
            www.hostinger.com
          </a>
        </p>
      </section>
      <section className="flex flex-col gap-3">
        <h2 className="subtitle">{t("Photos")}</h2>
        <p>
          {t("Chaque vendeur est responsable des photos de ses annonces. Les photos des articles de démonstration sont dans le domaine public ou sous licence CC0.")}
        </p>
      </section>
      <p>
        {t("Voir aussi la")}{" "}
        <Link href="/confidentialite" className="link">
          {t("politique de confidentialité")}
        </Link>
        .
      </p>
    </article>
  );
}
