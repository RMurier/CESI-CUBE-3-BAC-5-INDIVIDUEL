import { configureAxe, toHaveNoViolations, type JestAxe } from "jest-axe";

expect.extend(toHaveNoViolations);

type AxeResults = Awaited<ReturnType<JestAxe>>;

/**
 * Audit axe-core commun aux tests d'accessibilité : seuls les impacts serious et critical font
 * échouer. `color-contrast` est désactivée car jsdom ne calcule pas les styles (décision du
 * 2026-12-12, epic accessibilité).
 */
const axe: JestAxe = configureAxe({
  impactLevels: ["serious", "critical"],
  rules: { "color-contrast": { enabled: false } },
});

/**
 * Audite le fragment rendu (pas `document`) : la page est rendue hors de `layout.tsx`, les règles
 * de document (`html-has-lang`, `landmark-one-main`…) ne s'appliquent pas. En cas d'échec, jest-axe
 * nomme la règle, son aide et le HTML de l'élément fautif ; le nom du test nomme la page.
 */
export async function expectNoSeriousViolations(container: HTMLElement): Promise<void> {
  const results: AxeResults = await axe(container);
  expect(results).toHaveNoViolations();
}
