import { ArticleStatus, articleStatusLabel, type ArticleStatusCode } from "@/lib/api/catalog";

const STYLES: Record<ArticleStatusCode, string> = {
  [ArticleStatus.PendingReview]: "bg-sun text-ink",
  [ArticleStatus.Published]: "bg-success-soft text-success",
  [ArticleStatus.Rejected]: "bg-danger-soft text-danger",
  [ArticleStatus.Sold]: "bg-foreground text-background",
  [ArticleStatus.Removed]: "bg-surface text-muted line-through",
};

export function StatusBadge({ status }: { status: ArticleStatusCode }) {
  return (
    <span className={`shrink-0 rounded-md px-2.5 py-1 text-xs font-bold ${STYLES[status]}`}>
      {articleStatusLabel(status)}
    </span>
  );
}
