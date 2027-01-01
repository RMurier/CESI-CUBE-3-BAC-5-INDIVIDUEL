"use client";

import { useRouter } from "next/navigation";
import { useI18n, type I18n } from "@/lib/i18n";
import { LANGUAGE_COOKIE, type Language } from "@/lib/i18n/language";

const ONE_YEAR_SECONDS: number = 31_536_000;

/** Passe le site dans l'autre langue. Le choix est gardé un an dans ce navigateur. */
export function LanguageSwitch() {
  const { language }: I18n = useI18n();
  const router: ReturnType<typeof useRouter> = useRouter();
  const other: Language = language === "fr" ? "en" : "fr";

  function handleClick(): void {
    document.cookie = `${LANGUAGE_COOKIE}=${other}; path=/; max-age=${ONE_YEAR_SECONDS}; samesite=lax`;
    router.refresh(); // le serveur relit le cookie, la page garde ce qui était saisi
  }

  return (
    <button type="button" lang={other} onClick={handleClick} aria-label={other === "en" ? "English" : "Français"} className="font-semibold hover:underline">
      {other.toUpperCase()}
    </button>
  );
}
