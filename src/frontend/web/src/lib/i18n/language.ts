export type Language = "fr" | "en";

export const LANGUAGE_COOKIE: string = "lang";

/** Le choix de la personne d'abord, puis la première langue connue de son navigateur, puis le français. */
export function pickLanguage(chosen: string | undefined, acceptLanguage: string | null): Language {
  if (chosen === "fr" || chosen === "en") return chosen;
  for (const entry of (acceptLanguage ?? "").split(",")) {
    const code: string = entry.trim().slice(0, 2).toLowerCase();
    if (code === "fr" || code === "en") return code;
  }
  return "fr";
}
