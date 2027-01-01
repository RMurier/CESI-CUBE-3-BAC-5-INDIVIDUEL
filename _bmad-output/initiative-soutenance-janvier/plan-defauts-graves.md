---
title: 'Défauts graves et autoscaling de Catalog'
type: 'refactor'
ticket: ''
created: '2027-01-01'
status: 'built'
baseline_revision: '5b735d9'
route: 'oneshot'
route_source: 'pinned'
risk: 'medium'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Le ratio de dette ne dit pas quoi corriger. 14 défauts graves sont ouverts. Pendant le test de charge, les pods de
Catalog affichaient 200 à 300 % de CPU.

**Approach:** Remplacer l'indicateur par le nombre de défauts graves (objectif 0, bloquant), corriger les 14 sans changer le
comportement, et donner à Catalog un `requests` CPU réaliste en dev.

</frozen-after-approval>

## Implementation Notes

- Routes sorties des `Program.cs` de Catalog, Identity et Notification ; achat et modification d'article découpés.
- Trois tests sans vérification en ont une. Serveur de l'interface de charge réécrit avec une table de routes.

## Review Triage Log

- Corrigé (élevé) : modification d'article encore trop complexe ; sur une pull request, le contrôle lisait les défauts de `master`.
- Corrigé (faible) : le contrôle passait quand SonarQube était illisible ; texte du README sur les limites de dev.

## Verification

- Compilation, tests unitaires, analyseur Sonar, ESLint, `tsc` et Jest en local. Tests d'intégration et SonarQube en CI.
