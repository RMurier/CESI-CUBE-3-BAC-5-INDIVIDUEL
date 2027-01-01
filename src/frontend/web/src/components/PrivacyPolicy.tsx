"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { useI18n, type I18n } from "@/lib/i18n";

interface Usage {
  data: string;
  why: string;
  basis: string;
  kept: string;
}

const USAGES: readonly Usage[] = [
  {
    data: "Email, nom affiché, mot de passe (haché, illisible pour nous)",
    why: "Ouvrir votre compte et vous connecter",
    basis: "Contrat",
    kept: "Jusqu'à la suppression du compte",
  },
  {
    data: "Articles et photos",
    why: "Publier vos annonces, après un contrôle automatique",
    basis: "Contrat",
    kept: "Jusqu'à la suppression du compte. Seul le titre d'un article vendu reste, avec la commande",
  },
  {
    data: "Achats et ventes",
    why: "Suivre la livraison, payer le vendeur, tenir la comptabilité",
    basis: "Contrat, puis obligation légale",
    kept: "10 ans au moins (durée légale), sans votre nom ni votre email après la suppression du compte",
  },
  {
    data: "Offres de prix",
    why: "Négocier un article avec l'autre personne",
    basis: "Exécution du contrat",
    kept: "Jusqu'à la suppression du compte",
  },
  {
    data: "Notes de 1 à 5 après une vente",
    why: "Aider à choisir un vendeur ou un acheteur de confiance",
    basis: "Intérêt légitime (confiance)",
    kept: "Les notes reçues : jusqu'à la suppression du compte. Celles que vous donnez restent, sans votre nom",
  },
  {
    data: "Messages entre acheteur et vendeur",
    why: "Échanger sur un article. Un administrateur peut les lire pour la modération",
    basis: "Contrat et intérêt légitime (sécurité)",
    kept: "Jusqu'à la suppression du compte",
  },
  {
    data: "Notifications",
    why: "Vous tenir au courant de vos ventes et de vos achats",
    basis: "Contrat",
    kept: "Jusqu'à la suppression du compte",
  },
  {
    data: "Centres d'intérêt",
    why: "Vous prévenir quand un article correspond",
    basis: "Consentement, retirable dans Notifications, où vous choisissez aussi la fréquence des emails",
    kept: "Jusqu'au retrait ou à la suppression du compte",
  },
  {
    data: "Journaux techniques (identifiant de compte, connexions, erreurs)",
    why: "Protéger le site et corriger les pannes",
    basis: "Intérêt légitime (sécurité)",
    kept: "Le temps utile à l'analyse",
  },
];

function Section({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <section className="flex flex-col gap-3">
      <h2 className="subtitle">{title}</h2>
      {children}
    </section>
  );
}

export function PrivacyPolicy() {
  const { t }: I18n = useI18n();
  return (
    <article className="mx-auto flex w-full max-w-3xl flex-col gap-8">
      <div>
        <h1 className="title">{t("Politique de confidentialité")}</h1>
        <p className="mt-2 text-muted">{t("Collector.shop ne vend pas vos données et n'affiche pas de publicité ciblée.")}</p>
        <p className="mt-2">
          {t("Une question sur vos données ? Écrivez à l'éditeur du site, responsable de leur traitement :")}{" "}
          <a href="mailto:contact@romainmurier.com" className="link">
            contact@romainmurier.com
          </a>
          .
        </p>
      </div>

      <Section title={t("Ce que nous gardons")}>
        <ul className="flex flex-col gap-3">
          {USAGES.map((usage: Usage) => (
            <li key={usage.data} className="row">
              <p className="font-semibold">{t(usage.data)}</p>
              <dl className="mt-2 grid gap-x-4 gap-y-1 text-sm sm:grid-cols-[8rem_1fr] [&_dt]:text-muted">
                <dt>{t("Pourquoi")}</dt>
                <dd>{t(usage.why)}</dd>
                <dt>{t("Base légale")}</dt>
                <dd>{t(usage.basis)}</dd>
                <dt>{t("Durée")}</dt>
                <dd>{t(usage.kept)}</dd>
              </dl>
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t("Paiement")}>
        <p>
          {t("Votre carte, votre identité de vendeur et votre RIB partent directement de votre navigateur vers Stripe, notre prestataire de paiement. Collector ne les voit pas et ne les enregistre pas. Pour un achat, nous transmettons aussi votre email à Stripe. Stripe garde ses propres données selon ses obligations.")}
        </p>
      </Section>

      <Section title={t("Qui y a accès")}>
        <p>
          {t("Les administrateurs de Collector et nos prestataires techniques : l'hébergeur du site, Stripe pour les paiements, le service d'envoi des emails et l'outil de suivi des erreurs. L'autre personne d'une vente voit votre nom affiché et vos messages, jamais votre email : les emails et numéros de téléphone écrits dans les messages sont masqués.")}
        </p>
      </Section>

      <Section title={t("Cookies")}>
        <p>
          {t("Pas de cookie publicitaire ni de mesure d'audience, donc pas de bandeau à accepter. Un seul cookie retient la langue que vous choisissez. Votre session est gardée dans votre navigateur jusqu'à la déconnexion. Sur la page de paiement, Stripe peut déposer des cookies nécessaires à la sécurité et à la lutte contre la fraude.")}
        </p>
      </Section>

      <Section title={t("Vos droits")}>
        <p>
          {t("Depuis")}{" "}
          <Link href="/compte" className="link">
            {t("Mon compte")}
          </Link>
          {t(", vous pouvez télécharger vos données et supprimer votre compte. Vos centres d'intérêt se retirent dans")}{" "}
          <Link href="/notifications" className="link">
            {t("Notifications")}
          </Link>
          {t(". Votre nom et votre mot de passe se changent aussi dans Mon compte. Pour toute autre correction, pour limiter l'usage de vos données ou vous y opposer, écrivez-nous.")}
        </p>
        <p>
          {t("En cas de désaccord, vous pouvez saisir la")}{" "}
          <a href="https://www.cnil.fr/fr/plaintes" className="link">
            CNIL
          </a>
          .
        </p>
      </Section>
    </article>
  );
}
