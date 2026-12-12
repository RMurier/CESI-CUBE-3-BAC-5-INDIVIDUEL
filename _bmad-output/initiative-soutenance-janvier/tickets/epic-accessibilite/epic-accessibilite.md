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
refined: true
risk: medium
---

# L'accessibilité est vérifiée automatiquement en CI

## Description

Ajouter un audit axe-core sur les pages principales du frontend dans les tests Jest, corriger les violations trouvées, et faire échouer la CI sur toute violation serious ou critical.

## Outcome

Une régression d'accessibilité grave est détectée et bloquée avant déploiement.

## Requirements

- **E04-REQ-01 — Pages auditées:** Les tests frontend shall auditer avec axe-core les pages catalogue, détail article, connexion, inscription, compte, commandes et back-office.
- **E04-REQ-02 — Aucune violation grave:** Chaque page auditée shall présenter zéro violation axe-core d'impact serious ou critical.
- **E04-REQ-03 — Gate CI:** IF l'audit trouve une violation serious ou critical, THEN le job « Tests frontend » shall échouer.
- **E04-REQ-04 — Échec lisible:** IF l'audit échoue, THEN le rapport shall nommer la page, la règle axe et l'élément fautif.

## Invariants

- **INV-1 — CI bloquante:** hérité de l'initiative.

## Done when

- Les pages catalogue, détail article, connexion, inscription, compte, commandes et back-office passent axe-core sans violation serious ou critical.
- Une violation grave introduite fait échouer le job Tests frontend.

## References

- parent — _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md, section Capabilities

## Notes

- Decision: 2026-12-12 — pas de `prd-epic` ni de `ux-epic` : audit automatique de pages existantes, sans nouvel écran.
- Decision: 2026-12-12 — jsdom ne calcule pas les styles ; la règle `color-contrast` d'axe ne peut pas tourner en Jest et reste hors de cet audit (contraste vérifié à la main si besoin).
