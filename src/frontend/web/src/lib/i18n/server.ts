import { cookies, headers } from "next/headers";
import { LANGUAGE_COOKIE, pickLanguage, type Language } from "./language";

/** Langue de la requête en cours, pour le rendu côté serveur. */
export async function requestLanguage(): Promise<Language> {
  return pickLanguage((await cookies()).get(LANGUAGE_COOKIE)?.value, (await headers()).get("accept-language"));
}
