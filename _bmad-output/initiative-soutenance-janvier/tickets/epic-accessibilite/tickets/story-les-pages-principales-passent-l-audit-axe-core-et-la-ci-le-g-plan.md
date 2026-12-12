---
title: 'Audit axe-core des pages principales dans Jest, bloquant en CI'
type: feature
ticket: '1'
created: '2026-12-12'
status: built
baseline_revision: '2b3cb1c4a643a0a5f7035f8ef2206a82e9b84c14'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - src/frontend/web/AGENTS.md
  - src/frontend/web/jest.config.js
  - .github/workflows/pipeline.yml
  - _bmad-output/initiative-soutenance-janvier/tickets/epic-accessibilite/tickets/story-les-pages-principales-passent-l-audit-axe-core-et-la-ci-le-g.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** E04-REQ-01, E04-REQ-02, E04-REQ-03, E04-REQ-04, INV-1

**Problem:** Aucune vérification d'accessibilité n'existe : une image sans texte alternatif ou un champ sans libellé passerait la CI.

**Approach:** Un test Jest par page principale rend la page avec ses données simulées et l'audite avec axe-core (`jest-axe`), en ne retenant que les impacts serious et critical ; les violations trouvées sont corrigées dans le balisage ; le job « Tests frontend » existant exécute ces tests.

## Boundaries & Constraints

**Always:** INV-1 (un échec bloque le pipeline : le job « Tests frontend » est déjà dans les `needs` de sonar et build-and-push) ; 7 pages : catalogue (`/`), détail article, connexion, inscription, compte, commandes, back-office (`/admin`) ; seuls les impacts serious et critical font échouer ; le message d'échec nomme la page (nom du test), la règle et l'élément (E04-REQ-04) ; règle `color-contrast` désactivée (jsdom ne calcule pas les styles, décision du 2026-12-12) ; annotations de type TypeScript explicites.

**Never:** changer le comportement fonctionnel des pages ; ajouter Lighthouse, Playwright ou un navigateur (décision initiative du 2026-12-05) ; mettre `jest-axe` hors des `devDependencies`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E04-REQ-01/02 | Pages conformes | Les 7 pages rendues avec données simulées (liste non vide, utilisateur connecté si la page l'exige) | Zéro violation serious ou critical | — |
| E04-REQ-03 | Régression | Image sans `alt` ajoutée à une page auditée | `npm test` échoue | — |
| E04-REQ-04 | Message | Même régression | Sortie Jest : nom de la page, règle `image-alt`, HTML de l'élément | — |

</frozen-after-approval>

## Code Map

- `src/frontend/web/package.json` -- ajouter en `devDependencies` `jest-axe` (11.x) et `@types/jest-axe` ; `npm install` met à jour `package-lock.json`.
- `src/frontend/web/src/test/axe.ts` (nouveau) -- `configureAxe({ impactLevels: ["serious", "critical"], rules: { "color-contrast": { enabled: false } } })`, export `expectNoSeriousViolations(container: HTMLElement)` ; `expect.extend(toHaveNoViolations)`.
- `src/frontend/web/src/app/__tests__/accessibilite.test.tsx` (nouveau) -- `describe("accessibilité")`, un `it` par page nommé d'après la page ; réutiliser les mocks des tests existants (`catalogue-article.test.tsx`, `auth-pages.test.tsx`, `compte-notifications.test.tsx`, `commandes.test.tsx`, `admin.test.tsx` : `jest.mock("@/lib/api/...")`, `jest.mock("@/lib/auth-context")`, `next/navigation`) ; attendre le contenu chargé (`findBy…`) avant l'audit ; auditer `container` (pas `document`) : la page est rendue hors du `layout.tsx` (pas de `<html lang>`, de `<main>`), les règles de document comme `html-has-lang` ne s'appliquent donc pas au fragment.
- Pages et composants : `src/app/page.tsx`, `src/app/articles/[id]/ArticleDetailClient.tsx`, `src/app/login/page.tsx`, `src/app/register/page.tsx`, `src/app/compte/page.tsx`, `src/app/commandes/page.tsx`, `src/app/admin/page.tsx` -- corriger chaque violation trouvée (libellés de champs, `alt`, noms accessibles des boutons, hiérarchie) sans changer le comportement.
- `.github/workflows/pipeline.yml` -- job `test-frontend` lance déjà `npm test` : aucune modification attendue ; vérifier seulement.
- `README.md` §6 Stratégie de tests -- une ligne sur l'audit axe-core.

## Tasks & Acceptance

**Execution:**
- [x] `src/frontend/web/package.json` + `package-lock.json` -- dépendances de dev `jest-axe`, `@types/jest-axe` -- outil d'audit.
- [x] `src/frontend/web/src/test/axe.ts` -- configuration commune -- E04-REQ-02, 04.
- [x] `src/frontend/web/src/app/__tests__/accessibilite.test.tsx` -- 7 audits -- E04-REQ-01, 02.
- [x] Pages listées dans le Code Map -- corriger les violations serious et critical trouvées -- E04-REQ-02.
- [x] Vérification manuelle de la régression (image sans `alt`, puis retrait) -- E04-REQ-03, 04 ; noter la sortie dans Implementation Notes.
- [x] `README.md` §6 -- mention de l'audit -- documentation.

**Acceptance Criteria:**
- WHEN `npm test` tourne dans `src/frontend/web`, toutes les suites existantes et la nouvelle shall passer.
- WHEN `npm audit --omit=dev --audit-level=high` tourne, il shall rester vert (dépendances de dev uniquement).

## Implementation Notes

- Dépendances de dev : `jest-axe` 11.0.0 (embarque axe-core 4.12.1) et `@types/jest-axe` 3.5.9. `npm audit --omit=dev --audit-level=high` : 0 vulnérabilité.
- `src/test/axe.ts` : le type des résultats est dérivé de `JestAxe` (`Awaited<ReturnType<JestAxe>>`) plutôt qu'importé d'`axe-core`, pour ne pas dépendre d'un paquet transitif (les types embarquent axe-core 3.5, jest-axe exécute 4.12).
- `accessibilite.test.tsx` : 7 tests ; le back-office est audité onglet par onglet (Catégories, Articles, Utilisateurs, Chat) ; le compte est rendu en vendeur avec une boutique connue et le bloc Paiements réel (API mockée) ; le détail article en acheteur connecté (bouton Acheter visible).
- Aucune violation serious ou critical trouvée sur les 7 pages : aucune correction de balisage n'a été nécessaire (le balisage avait déjà des libellés englobants, des `aria-label` sur les boutons d'action et des `th scope`).
- Régression vérifiée (puis retirée) : `<img src="/logo.png" />` ajouté sous le `h1` de `login/page.tsx`. Sortie :
  ```
  ● accessibilité (axe-core, impacts serious et critical) › connexion (/login)
    Expected the HTML found at $('img') to have no violations:
    <img src="/logo.png">
    Received:
    "Images must have alternative text (image-alt)"
  ```
- CI : le job `test-frontend` lance déjà `npm test -- --ci` et figure dans les `needs` de `sonar` et `build-and-push` : pipeline non modifié.

## Plan Change Log

## Review Triage Log

Passe 1 (quick) : 1 medium, 2 low.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | Callbacks `jest.mock`, `beforeEach`, `it` sans type de retour | low | rejeté | Même forme que toutes les suites existantes (`commandes.test.tsx`…) ; les valeurs et fixtures nouvelles sont typées. Annoter chaque callback de test n'apporte rien et diverge du reste du dépôt. |
| 2 | Rien n'automatise la preuve que l'audit peut échouer | medium | patch | Si le filtre `impactLevels` (lu par jest-axe dans `results.toolOptions`) cessait de marcher, les 7 audits passeraient en silence. Test ajouté : une image sans `alt` doit faire échouer `expectNoSeriousViolations` avec `image-alt`. |
| 3 | `src/test/axe.ts` compté comme code de production par Sonar | low | patch | Les exclusions Sonar ne couvrent que `__tests__` et `*.test.*` ; exclusion ajoutée. |

## Design Notes

```ts
const axe: JestAxe = configureAxe({
  impactLevels: ["serious", "critical"],
  rules: { "color-contrast": { enabled: false } },
});
```

## Verification

**Commands:**
- `cd src/frontend/web && npx tsc --noEmit` -- expected: aucune erreur
- `cd src/frontend/web && npx jest src/app/__tests__/accessibilite.test.tsx` -- expected: 7 tests verts
- `cd src/frontend/web && npx jest` -- expected: toutes les suites vertes
- `cd src/frontend/web && npm audit --omit=dev --audit-level=high` -- expected: code 0
