"use client";

import { useI18n, type I18n } from "@/lib/i18n";

export default function MessagesPage() {
  const { t }: I18n = useI18n();
  return <p className="panel text-center text-muted">{t("Choisissez une conversation.")}</p>;
}
