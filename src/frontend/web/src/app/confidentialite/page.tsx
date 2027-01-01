import type { Metadata } from "next";
import Link from "next/link";
import type { ReactNode } from "react";

export const metadata: Metadata = { title: "Confidentialité | Collector.shop" };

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

export default function PrivacyPage() {
  return (
    <article className="mx-auto flex w-full max-w-3xl flex-col gap-8">
      <div>
        <h1 className="title">Politique de confidentialité</h1>
        <p className="mt-2 text-muted">Collector.shop ne vend pas vos données et n&apos;affiche pas de publicité ciblée.</p>
        <p className="mt-2">
          Une question sur vos données ? Écrivez à l&apos;éditeur du site, responsable de leur traitement :{" "}
          <a href="mailto:contact@romainmurier.com" className="link">
            contact@romainmurier.com
          </a>
          .
        </p>
      </div>

      <Section title="Ce que nous gardons">
        <ul className="flex flex-col gap-3">
          {USAGES.map((usage: Usage) => (
            <li key={usage.data} className="row">
              <p className="font-semibold">{usage.data}</p>
              <dl className="mt-2 grid gap-x-4 gap-y-1 text-sm sm:grid-cols-[8rem_1fr] [&_dt]:text-muted">
                <dt>Pourquoi</dt>
                <dd>{usage.why}</dd>
                <dt>Base légale</dt>
                <dd>{usage.basis}</dd>
                <dt>Durée</dt>
                <dd>{usage.kept}</dd>
              </dl>
            </li>
          ))}
        </ul>
      </Section>

      <Section title="Paiement">
        <p>
          Votre carte, votre identité de vendeur et votre RIB partent directement de votre navigateur vers Stripe, notre prestataire de
          paiement. Collector ne les voit pas et ne les enregistre pas. Pour un achat, nous transmettons aussi votre email à Stripe. Stripe garde ses propres données selon ses obligations.
        </p>
      </Section>

      <Section title="Qui y a accès">
        <p>
          Les administrateurs de Collector et nos prestataires techniques : l&apos;hébergeur du site, Stripe pour les paiements, le service
          d&apos;envoi des emails et l&apos;outil de suivi des erreurs. L&apos;autre personne d&apos;une vente voit votre nom affiché et vos
          messages, jamais votre email : les emails et numéros de téléphone écrits dans les messages sont masqués.
        </p>
      </Section>

      <Section title="Cookies">
        <p>
          Pas de cookie publicitaire ni de mesure d&apos;audience, donc pas de bandeau à accepter. Votre session est gardée dans votre navigateur
          jusqu&apos;à la déconnexion. Sur la page de paiement, Stripe peut déposer des cookies nécessaires à la sécurité et à la lutte contre
          la fraude.
        </p>
      </Section>

      <Section title="Vos droits">
        <p>
          Depuis{" "}
          <Link href="/compte" className="link">
            Mon compte
          </Link>
          , vous pouvez télécharger vos données et supprimer votre compte. Vos centres d&apos;intérêt se retirent dans{" "}
          <Link href="/notifications" className="link">
            Notifications
          </Link>
          . Votre nom et votre mot de passe se changent aussi dans Mon compte. Pour toute autre correction, pour limiter
          l&apos;usage de vos données ou vous y opposer, écrivez-nous.
        </p>
        <p>
          En cas de désaccord, vous pouvez saisir la{" "}
          <a href="https://www.cnil.fr/fr/plaintes" className="link">
            CNIL
          </a>
          .
        </p>
      </Section>
    </article>
  );
}
