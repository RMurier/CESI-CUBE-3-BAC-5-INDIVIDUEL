"use client";

import { useI18n, type I18n } from "@/lib/i18n";
import { ArticleStatus, articleStatusLabel, type ArticleStatusCode } from "@/lib/api/catalog";

const STYLES: Record<ArticleStatusCode, string> = {
  [ArticleStatus.PendingReview]: "bg-warning-soft text-warning",
  [ArticleStatus.Published]: "bg-success-soft text-success",
  [ArticleStatus.Rejected]: "bg-danger-soft text-danger",
  [ArticleStatus.Sold]: "bg-surface text-foreground",
  [ArticleStatus.Removed]: "bg-surface text-muted line-through",
};

export function StatusBadge({ status }: { status: ArticleStatusCode }) {
  const { t }: I18n = useI18n();
  return (
    <span className={`shrink-0 rounded-md px-2.5 py-1 text-xs font-semibold ${STYLES[status]}`}>
      {t(articleStatusLabel(status))}
    </span>
  );
}
