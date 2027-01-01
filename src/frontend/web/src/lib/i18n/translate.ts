import { en } from "./en";
import type { Language } from "./language";
import { AUTOMATIC_MESSAGE, PLACEHOLDER_NAMES, SERVER_TEXTS } from "./server-texts";

/** Remplace {0}, {1}… par les valeurs données. */
function fill(text: string, values: readonly (string | number)[]): string {
  return values.length === 0 ? text : text.replaceAll(/\{(\d)\}/g, (_: string, index: string) => String(values[Number(index)]));
}

/** "1 250,00 €" devient "€1,250.00" ; tout le reste, comme un titre, est gardé. */
function englishAmount(value: string): string {
  const match: RegExpExecArray | null = /^(\d[\d\s]*),(\d{2}) €$/.exec(value);
  return match ? `€${Number(match[1].replaceAll(/\s/g, "")).toLocaleString("en-GB")}.${match[2]}` : value;
}

/** Textes composés par les services, avec un titre ou un montant dedans. */
function translateServerText(text: string): string {
  for (const [pattern, english] of SERVER_TEXTS) {
    const match: RegExpExecArray | null = pattern.exec(text);
    if (match) return fill(english, match.slice(1).map(englishAmount));
  }
  return text;
}

/** Le texte français sert de clé : sans traduction, il s'affiche tel quel plutôt que de laisser un trou. */
export function translate(language: Language, text: string, ...values: readonly (string | number)[]): string {
  if (language === "fr") return fill(text, values);
  return fill(Object.hasOwn(en, text) ? en[text] : translateServerText(text), values);
}

/** Ne traduit que les messages automatiques : ce que quelqu'un a tapé reste tel quel. */
export function translateMessage(t: (text: string) => string, content: string): string {
  return AUTOMATIC_MESSAGE.test(content) ? t(content) : content;
}

export function translateName(t: (text: string) => string, name: string): string {
  return PLACEHOLDER_NAMES.includes(name) ? t(name) : name;
}
