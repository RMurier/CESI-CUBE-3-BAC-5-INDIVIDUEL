import Link from "next/link";

export function Footer() {
  return (
    <footer className="mt-auto border-t border-line text-sm text-muted">
      <div className="mx-auto flex max-w-7xl flex-wrap justify-between gap-x-6 gap-y-2 px-4 py-6 sm:px-6">
        <p>Collector.shop, la vente d&apos;objets de collection entre particuliers.</p>
        <Link href="/confidentialite" className="hover:underline">
          Confidentialité
        </Link>
      </div>
    </footer>
  );
}
