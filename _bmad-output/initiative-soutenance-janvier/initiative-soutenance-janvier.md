---
type: initiative
title: "Le POC Collector est prêt pour la soutenance de janvier 2027"
okrs: []
sources:
  - README.md
  - Grille_eval_bloc_INFMAALSIA2V_Superviser_dev_apps_logicielles.xlsx
  - Consignes eval bloc Superviser et Assurer Développment.pdf
companions:
  - AGENTS.md
risk: medium
---

# Le POC Collector est prêt pour la soutenance de janvier 2027

## Description

Dernière ligne droite avant la soutenance (20 min + 15 min d'échange, jury de développeurs) : prouver le parcours métier de bout en bout en CI, rendre l'exploitation observable (connexions et erreurs dans Omnia), fournir au jury un dossier technique lisible (ADR, plan de remédiation, limites assumées) et garantir un niveau d'accessibilité vérifié automatiquement. Source : README §12.1 (étapes 2, 3 et 5) et §12 (questions ouvertes).

## Outcome

Le jury voit en CI le parcours article → modération → notification, lit les décisions et limites dans `docs/`, et constate un audit d'accessibilité bloquant.

## Capabilities

| ID | Capability / Workstream | Owning Children | OKRs Moved |
| --- | --- | --- | --- |
| CAP-1 | Test d'acceptation de bout en bout du parcours article → modération → notification, bloquant en CI (critère grille #7) | epic-test-acceptation-e2e | — |
| CAP-2 | Traçage des connexions réussies et échouées dans Omnia (critères #5, #8) | epic-tracage-connexions | — |
| CAP-3 | Dossier technique : ADR, plan de remédiation, limites de ressources dev documentées (critères #1, #8) | epic-dossier-soutenance | — |
| CAP-4 | Audit d'accessibilité automatisé (axe-core) bloquant en CI | epic-accessibilite | — |

## Invariants

- **INV-1 — CI bloquante:** Le pipeline shall bloquer tout déploiement quand un test ou un contrôle ajouté par cette initiative échoue.
- **INV-2 — Pas de nouvel outil opéré:** Les livrables shall réutiliser la stack actée (README §4) sans service hébergé supplémentaire.
- **INV-3 — Données personnelles:** IF un log part vers Omnia, THEN il shall exclure mots de passe et emails en clair.

## Done when

- Le pipeline exécute le test d'acceptation de bout en bout et échoue s'il casse (CAP-1, INV-1).
- Un échec de connexion apparaît dans Omnia sans email ni mot de passe en clair (CAP-2, INV-3).
- `docs/adr/` couvre chaque décision du README §4 et `docs/plan-remediation.md` couvre chaque limite connue (CAP-3).
- axe-core fait échouer la CI sur une violation serious ou critical (CAP-4, INV-1).

## Boundaries

- Non-goal: internationalisation. Le site reste uniquement en français (décision du 2026-12-05).
- Non-goal: score Lighthouse en CI (décision du 2026-12-05 : axe-core seul).
- Non-goal: diapositives et répétition de la soutenance elle-même.
- Touch point: `.github/workflows/pipeline.yml` — nouveaux jobs ou étapes ; owner: epic-test-acceptation-e2e, epic-accessibilite.

## References

- readme — README.md, section 12.1 Feuille de route
- readme — README.md, section 4 Décisions d'architecture actées
- readme — README.md, section Limites connues / dette assumée

## Notes

- Decision: 2026-12-05 — pas d'i18n : site uniquement en français (marché français, choix assumé face à l'exigence transverse du contexte).
- Decision: 2026-12-05 — accessibilité vérifiée par axe-core seul (pas de Lighthouse) ; recommandation de Sofia acceptée.
- Decision: 2026-12-05 — ordre de construction : test E2E (le plus risqué), traçage des connexions, dossier, accessibilité.
- Decision: 2026-12-05 — un epic par capacité ; le traçage des connexions est un epic d'une story (capacité distincte, livrable seul).
