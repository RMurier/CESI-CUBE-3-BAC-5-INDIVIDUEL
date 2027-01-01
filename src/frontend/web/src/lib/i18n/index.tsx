"use client";

import { createContext, useContext, useMemo, type ReactNode } from "react";
import type { Language } from "./language";
import { translate } from "./translate";

export interface I18n {
  language: Language;
  /** Pour les prix et les dates. */
  locale: string;
  t: (text: string, ...values: readonly (string | number)[]) => string;
}

function build(language: Language): I18n {
  return {
    language,
    locale: language === "en" ? "en-GB" : "fr-FR",
    t: (text: string, ...values: readonly (string | number)[]) => translate(language, text, ...values),
  };
}

const I18nContext = createContext<I18n>(build("fr"));

export function I18nProvider({ language, children }: Readonly<{ language: Language; children: ReactNode }>) {
  const value: I18n = useMemo(() => build(language), [language]);
  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>;
}

export function useI18n(): I18n {
  return useContext(I18nContext);
}
