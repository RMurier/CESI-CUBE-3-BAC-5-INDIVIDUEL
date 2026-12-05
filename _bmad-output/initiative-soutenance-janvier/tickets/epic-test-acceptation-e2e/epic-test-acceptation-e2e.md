---
type: epic
title: "Le parcours article → modération → notification est prouvé en CI"
parent: initiative-soutenance-janvier
covers: [CAP-1]
okrs: []
invariants: [INV-1, INV-2]
sources:
  - _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md
companions: []
after: []
refined: true
risk: high
---

# Le parcours article → modération → notification est prouvé en CI

## Description

Un test d'acceptation fait tourner le fil rouge métier (README §5) sur les services réels reliés par RabbitMQ : un vendeur soumet un article, Moderation le contrôle, Catalog le publie, Notification avertit l'acheteur abonné. C'est le 3ᵉ type de test exigé par la grille (critère #7).

## Outcome

Le jury constate en CI que le parcours métier complet fonctionne et qu'une régression bloque le déploiement.

## Invariants

- **INV-1 — CI bloquante:** hérité de l'initiative.
- **INV-2 — Pas de nouvel outil opéré:** hérité de l'initiative.

## Requirements

- **E01-REQ-01 — Publication de bout en bout:** WHEN un vendeur soumet un article conforme, le test d'acceptation shall constater l'article dans `GET /articles` de Catalog.
- **E01-REQ-02 — Notification de l'abonné:** WHEN l'article publié correspond au mot-clé d'un acheteur abonné, le test shall constater une notification in-app pour cet acheteur.
- **E01-REQ-03 — Rejet par la modération:** IF l'article dépasse le prix maximal raisonnable de Moderation, THEN le test shall constater le statut Rejected avec un motif.
- **E01-REQ-04 — Pas de notification sur rejet:** IF l'article est rejeté, THEN le test shall constater qu'aucune notification n'est créée pour l'abonné.
- **E01-REQ-05 — Services réels:** Le test shall s'exécuter contre les images Docker des services, reliées par un RabbitMQ réel.
- **E01-REQ-06 — Comptes réels:** Le test shall obtenir ses jetons via l'inscription et la connexion d'Identity, sans jeton fabriqué.
- **E01-REQ-07 — Délai borné:** IF une transition asynchrone n'est pas observée en 60 secondes, THEN le test shall échouer en nommant l'étape manquante.
- **E01-REQ-08 — Gate CI:** IF le test d'acceptation échoue, THEN le pipeline shall bloquer la construction des images et les déploiements.

## Story Coverage Matrix

| Story | Chunky Vertical Slice | Requirements Covered | Binding Invariants | OKRs Moved |
| --- | --- | --- | --- | --- |
| **S1** | Le fil rouge article → modération → notification tourne en CI sur les vrais services, cas nominal et rejet | E01-REQ-01 à E01-REQ-08 | INV-1, INV-2 | — |

## Done when

- Le pipeline exécute le test sur chaque push et chaque PR backend, et échoue s'il casse.
- Le test traverse au moins Catalog, Moderation et Notification via un vrai RabbitMQ.

## References

- parent — _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md, section Capabilities

## Notes

- Decision: 2026-12-05 — exécution via un fichier compose dédié aux tests (images construites depuis les Dockerfiles existants), pas de multi-hôte in-process : c'est la seule option qui exerce les vrais conteneurs et le vrai RabbitMQ. Choix délégué à Sofia par l'utilisateur.
- Decision: 2026-12-05 — en environnement de test d'acceptation uniquement, une seule instance SQL Server héberge les 5 bases (une base par service) pour tenir dans la mémoire d'un runner GitHub ; l'isolation « une instance par service » (README §4) reste la règle de dev/uat/prod.
- Decision: 2026-12-05 — cas de rejet déterministe : prix supérieur au seuil de Moderation (50 000 €).
