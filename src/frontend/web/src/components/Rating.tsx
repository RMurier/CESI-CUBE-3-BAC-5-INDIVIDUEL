"use client";

import type { Reputation } from "@/lib/api/catalog";
import { useI18n, type I18n } from "@/lib/i18n";

const NUMBER: Intl.NumberFormatOptions = { maximumFractionDigits: 1 };

/** Note moyenne, par exemple « ★ 4,5/5 (2 notes) ». */
export function Rating({ reputation }: Readonly<{ reputation: Reputation }>) {
  const { t, locale }: I18n = useI18n();
  const number: Intl.NumberFormat = new Intl.NumberFormat(locale, NUMBER);
  if (reputation.average === null) return <span className="text-sm text-muted">{t("Pas encore de note")}</span>;
  return (
    <span className="text-sm font-semibold">
      <span aria-hidden="true">★ </span>
      {number.format(reputation.average)}/5{" "}
      <span className="font-normal text-muted">
        ({reputation.count} {reputation.count > 1 ? t("notes") : t("note")})
      </span>
    </span>
  );
}
