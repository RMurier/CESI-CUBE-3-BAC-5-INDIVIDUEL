import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = { title: "Mentions légales | Collector.shop" };

export default function LegalNoticePage() {
  return (
    <article className="mx-auto flex w-full max-w-3xl flex-col gap-8">
      <h1 className="title">Mentions légales</h1>
      <section className="flex flex-col gap-3">
        <h2 className="subtitle">Éditeur</h2>
        <p>Collector.shop est édité par un particulier.</p>
        <p>
          Contact :{" "}
          <a href="mailto:contact@romainmurier.com" className="link">
            contact@romainmurier.com
          </a>
        </p>
      </section>
      <section className="flex flex-col gap-3">
        <h2 className="subtitle">Hébergeur</h2>
        <p>Hostinger International Ltd., 61 Lordou Vironos Street, 6023 Larnaca, Chypre.</p>
        <p>
          <a href="https://www.hostinger.com" className="link">
            www.hostinger.com
          </a>
        </p>
      </section>
      <section className="flex flex-col gap-3">
        <h2 className="subtitle">Photos</h2>
        <p>
          Chaque vendeur est responsable des photos de ses annonces. Les photos des articles de démonstration sont dans le domaine public ou sous licence CC0.
        </p>
      </section>
      <p>
        Voir aussi la{" "}
        <Link href="/confidentialite" className="link">
          politique de confidentialité
        </Link>
        .
      </p>
    </article>
  );
}
