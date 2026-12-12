---
id: 1
type: story
title: "Les pages principales passent l'audit axe-core et la CI le garantit"
parent: epic-accessibilite
covers: [E04-REQ-01, E04-REQ-02, E04-REQ-03, E04-REQ-04]
okrs: []
invariants: [INV-1]
context:
  - src/frontend/web/AGENTS.md
  - src/frontend/web/jest.config.js
  - .github/workflows/pipeline.yml
after: []
refined: true
hitl: false
risk: medium
---

# Les pages principales passent l'audit axe-core et la CI le garantit

## Description

Les tests Jest du frontend auditent les pages principales avec axe-core, les violations graves trouvées sont corrigées, et toute nouvelle violation grave fait échouer la CI.

## Requirements

- **E04-REQ-01 — Pages auditées:** Les tests frontend shall auditer avec axe-core les pages catalogue, détail article, connexion, inscription, compte, commandes et back-office.
- **E04-REQ-02 — Aucune violation grave:** Chaque page auditée shall présenter zéro violation axe-core d'impact serious ou critical.
- **E04-REQ-03 — Gate CI:** IF l'audit trouve une violation serious ou critical, THEN le job « Tests frontend » shall échouer.
- **E04-REQ-04 — Échec lisible:** IF l'audit échoue, THEN le rapport shall nommer la page, la règle axe et l'élément fautif.

## Invariants & Boundaries

- Binding invariants: `INV-1` (CI bloquante)
- Must not change: le comportement fonctionnel des pages ; les corrections se limitent au balisage et aux attributs d'accessibilité.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E04-REQ-01, 02 | Les 7 pages rendues dans Jest, avec leurs données simulées | Zéro violation serious ou critical par page | Test Jest |
| E04-REQ-03 | Image sans texte alternatif ajoutée volontairement à une page auditée | Le job « Tests frontend » échoue | Run CI ou `npm test` local |
| E04-REQ-04 | Même violation | Le message cite la page, la règle `image-alt` et l'élément | Lecture de la sortie Jest |

Verify: le job « Tests frontend » passe ; une image sans texte alternatif ajoutée volontairement le fait échouer.

## References

- parent — _bmad-output/initiative-soutenance-janvier/tickets/epic-accessibilite/epic-accessibilite.md, section Requirements

## Notes

- Decision: 2026-12-12 — jsdom ne calcule pas les styles ; la règle `color-contrast` reste hors de cet audit (voir l'epic).
