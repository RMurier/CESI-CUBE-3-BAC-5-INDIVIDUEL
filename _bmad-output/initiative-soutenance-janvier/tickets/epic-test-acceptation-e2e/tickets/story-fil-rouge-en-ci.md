---
id: 1
type: story
title: "Le fil rouge article → modération → notification tourne en CI"
parent: epic-test-acceptation-e2e
covers: [E01-REQ-01, E01-REQ-02, E01-REQ-03, E01-REQ-04, E01-REQ-05, E01-REQ-06, E01-REQ-07, E01-REQ-08]
okrs: []
invariants: [INV-1, INV-2]
context:
  - docker-compose.yml
  - .github/workflows/pipeline.yml
  - README.md
after: []
refined: true
hitl: false
risk: high
---

# Le fil rouge article → modération → notification tourne en CI

## Description

Prouver en CI, sur les images Docker réelles, le parcours métier démontré en soutenance : un article conforme est publié et notifie l'acheteur abonné, un article suspect est rejeté sans notification.

## Requirements

- **E01-REQ-01 — Publication de bout en bout:** WHEN un vendeur soumet un article conforme, le test d'acceptation shall constater l'article dans `GET /articles` de Catalog.
- **E01-REQ-02 — Notification de l'abonné:** WHEN l'article publié correspond au mot-clé d'un acheteur abonné, le test shall constater une notification in-app pour cet acheteur.
- **E01-REQ-03 — Rejet par la modération:** IF l'article dépasse le prix maximal raisonnable de Moderation, THEN le test shall constater le statut Rejected avec un motif.
- **E01-REQ-04 — Pas de notification sur rejet:** IF l'article est rejeté, THEN le test shall constater qu'aucune notification n'est créée pour l'abonné.
- **E01-REQ-05 — Services réels:** Le test shall s'exécuter contre les images Docker des services, reliées par un RabbitMQ réel.
- **E01-REQ-06 — Comptes réels:** Le test shall obtenir ses jetons via l'inscription et la connexion d'Identity, sans jeton fabriqué.
- **E01-REQ-07 — Délai borné:** IF une transition asynchrone n'est pas observée en 60 secondes, THEN le test shall échouer en nommant l'étape manquante.
- **E01-REQ-08 — Gate CI:** IF le test d'acceptation échoue, THEN le pipeline shall bloquer la construction des images et les déploiements.

## Invariants & Boundaries

- Binding invariants: `INV-1` (CI bloquante), `INV-2` (pas de nouvel outil opéré)
- Must not change: le `docker-compose.yml` de développement local, les tests unitaires et d'intégration existants, l'isolation SQL par service en dev/uat/prod.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E01-REQ-01, 02, 06 | Acheteur abonné au mot-clé « Figurine » ; vendeur soumet « Figurine Zelda » à 40 € | Article dans `GET /articles` ; notification in-app pour l'acheteur | Test `Category=Acceptance` |
| E01-REQ-03, 04 | Vendeur soumet « Figurine rare » à 60 000 € | Statut Rejected avec motif ; aucune notification pour l'abonné | Test `Category=Acceptance` |
| E01-REQ-07 | Consumer de publication arrêté | Échec en ≤ 60 s nommant l'étape « publication » | Exécution locale manuelle |
| E01-REQ-05, 08 | PR backend | Job « Tests d'acceptation » exécuté ; un échec saute build-and-push et déploiements | Run GitHub Actions |

Verify: sur une PR backend, le job « Tests d'acceptation » est vert, et un test cassé volontairement bloque les déploiements.

## References

- parent — _bmad-output/initiative-soutenance-janvier/tickets/epic-test-acceptation-e2e/epic-test-acceptation-e2e.md, section Requirements
- readme — README.md, section 5 Architecture technique proposée (fil rouge)
- readme — README.md, section 6 Stratégie de tests

## Notes

- Decision: 2026-12-05 — un compose dédié aux tests, une instance SQL Server unique pour les 5 bases en test d'acceptation (voir l'epic).
- Assumption: les tests vivent dans un nouveau projet de tests .NET filtré par `Category=Acceptance`, à côté des projets existants.
- Check supplémentaire (risque high) : vérifier que le job ne rallonge pas le pipeline de plus de 10 minutes.
