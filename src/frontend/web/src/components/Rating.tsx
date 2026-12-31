import type { Reputation } from "@/lib/api/catalog";

const number: Intl.NumberFormat = new Intl.NumberFormat("fr-FR", { maximumFractionDigits: 1 });

/** Note moyenne, par exemple « ★ 4,5/5 (2 notes) ». */
export function Rating({ reputation }: Readonly<{ reputation: Reputation }>) {
  if (reputation.average === null) return <span className="text-sm text-muted">Pas encore de note</span>;
  return (
    <span className="text-sm font-semibold">
      <span aria-hidden="true">★ </span>
      {number.format(reputation.average)}/5{" "}
      <span className="font-normal text-muted">
        ({reputation.count} {reputation.count > 1 ? "notes" : "note"})
      </span>
    </span>
  );
}
