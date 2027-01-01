import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { fireEvent, render, screen } from "@testing-library/react";
import { useRouter } from "next/navigation";
import ts from "typescript";
import { LanguageSwitch } from "@/components/LanguageSwitch";
import { Rating } from "@/components/Rating";
import { I18nProvider } from "@/lib/i18n";
import { en } from "@/lib/i18n/en";
import { pickLanguage } from "@/lib/i18n/language";
import { translate, translateMessage, translateName } from "@/lib/i18n/translate";
import { expectNoSeriousViolations } from "@/test/axe";

jest.mock("next/navigation", () => ({ useRouter: jest.fn() }));

/** Textes du site : appels à t(), messages d'erreur, et phrases françaises écrites dans les constantes. */
function siteTexts(folder: string): string[] {
  const texts: string[] = [];
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const path: string = join(folder, entry.name);
    if (entry.isDirectory()) {
      if (!["__tests__", "i18n", "test"].includes(entry.name)) texts.push(...siteTexts(path));
    } else if (/\.tsx?$/.test(path) && entry.name !== "demo-data.ts") {
      const visit = (node: ts.Node): void => {
        if (ts.isStringLiteral(node) && /[a-zà-ÿ]{2}/i.test(node.text)) {
          const parent: ts.Node = node.parent;
          const translated: boolean = ts.isCallExpression(parent) && /^(t|translate)$/.test(parent.expression.getText());
          if (translated || /[à-ÿÀ-Þ]|^Impossible /.test(node.text)) texts.push(node.text);
        }
        ts.forEachChild(node, visit);
      };
      const kind: ts.ScriptKind = path.endsWith("x") ? ts.ScriptKind.TSX : ts.ScriptKind.TS;
      visit(ts.createSourceFile(path, readFileSync(path, "utf8"), ts.ScriptTarget.Latest, true, kind));
    }
  }
  return texts;
}

const placeholders = (text: string): string[] => (text.match(/\{\d\}/g) ?? []).sort((a: string, b: string) => a.localeCompare(b));

describe("langues", () => {
  it("chaque texte du site a sa traduction anglaise", () => {
    const ignored: string[] = ["Collector.shop", "Français", "useAuth doit être utilisé à l'intérieur de <AuthProvider>."];
    const texts: string[] = siteTexts(join(process.cwd(), "src"));
    expect(texts.length).toBeGreaterThan(400);
    expect([...new Set(texts)].filter((text: string) => !(text in en) && !ignored.includes(text))).toEqual([]);
  });

  it("chaque traduction garde les mêmes valeurs à insérer", () => {
    expect(Object.entries(en).filter(([fr, english]: [string, string]) => placeholders(fr).join() !== placeholders(english).join())).toEqual([]);
  });

  it.each([
    ["en", "fr-FR,fr;q=0.9", "en"],
    [undefined, "en-US,en;q=0.9,fr;q=0.8", "en"],
    [undefined, "de-DE,de;q=0.9", "fr"],
    ["es", null, "fr"],
  ])("cookie %s et navigateur %s : %s", (cookie: string | undefined, header: string | null, expected: string) => {
    expect(pickLanguage(cookie, header)).toBe(expected);
  });

  it("traduit les textes composés par les services et laisse les autres tels quels", () => {
    expect(translate("en", "Un acheteur propose 70,00 € pour « Game Boy ».")).toBe("A buyer offers €70.00 for “Game Boy”.");
    expect(translate("en", "Le colis est parti. Numéro de suivi : CS123.")).toBe("The parcel has been sent. Tracking number: CS123.");
    expect(translate("en", "Texte inconnu {0}")).toBe("Texte inconnu {0}");
    expect(translate("en", "constructor")).toBe("constructor");
    expect(translate("fr", "Acheter à {0}", "70 €")).toBe("Acheter à 70 €");
  });

  it("ne touche pas à ce que les gens écrivent", () => {
    const t = (text: string): string => translate("en", text);
    expect(translateMessage(t, "Vendu")).toBe("Vendu");
    expect(translateMessage(t, "Nouvelle offre : 1250,00 €.")).toBe("New offer: €1,250.00.");
    expect(translateName(t, "Camille")).toBe("Camille");
    expect(translateName(t, "Compte supprimé")).toBe("Deleted account");
  });

  it("affiche les composants en anglais, nombres compris", () => {
    render(
      <I18nProvider language="en">
        <Rating reputation={{ average: 4.5, count: 2 }} />
      </I18nProvider>,
    );
    expect(screen.getByText(/4\.5\/5/)).toHaveTextContent("(2 ratings)");
  });

  it("le bouton retient l'autre langue et recharge les textes", async () => {
    const refresh: jest.Mock = jest.fn();
    (useRouter as jest.Mock).mockReturnValue({ refresh });
    const { container } = render(<LanguageSwitch />);
    await expectNoSeriousViolations(container);
    fireEvent.click(screen.getByRole("button", { name: "English" }));
    expect(document.cookie).toContain("lang=en");
    expect(refresh).toHaveBeenCalled();
  });
});
