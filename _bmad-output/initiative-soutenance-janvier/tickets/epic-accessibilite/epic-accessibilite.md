---
type: epic
title: "L'accessibilité est vérifiée automatiquement en CI"
parent: initiative-soutenance-janvier
covers: [CAP-4]
okrs: []
invariants: [INV-1]
sources:
  - _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md
companions: []
after: []
refined: false
risk: medium
---

# L'accessibilité est vérifiée automatiquement en CI

## Description

Ajouter un audit axe-core sur les pages principales du frontend dans les tests Jest, corriger les violations trouvées, et faire échouer la CI sur toute violation serious ou critical.

## Outcome

Une régression d'accessibilité grave est détectée et bloquée avant déploiement.

## Invariants

- **INV-1 — CI bloquante:** hérité de l'initiative.

## Done when

- Les pages catalogue, détail article, connexion, inscription, compte, commandes et back-office passent axe-core sans violation serious ou critical.
- Une violation grave introduite fait échouer le job Tests frontend.

## References

- parent — _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md, section Capabilities
