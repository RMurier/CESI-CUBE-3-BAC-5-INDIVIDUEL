---
title: 'Un SQL Server par environnement, un utilisateur par service'
type: refactor
ticket: ''
created: '2026-12-27'
status: built
baseline_revision: '1a3a7f76719fd4f08cab8a9729dbc2100a855010'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - README.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Cinq instances SQL Server par environnement, soit quinze, sont démesurées pour un seul serveur ; les services utilisent `sa`.

**Approach:** Une instance par environnement, une base et un utilisateur limité par service. Chaque pod ne reçoit que ses propres secrets, sinon la séparation des utilisateurs serait fictive.

**Approbation :** proposition de l'utilisateur du 2026-12-27 (« 1 serveur par environnement + 1 bdd / service avec un user séparé »). Remplace les décisions README §4 du 2026-10-11 et du 2026-10-16.

## Boundaries & Constraints

**Always:** un service ne lit jamais la base d'un autre ; `sa` ne sort pas du pod SQL Server ; script d'initialisation idempotent, le même en acceptation et dans le chart.

**Never:** modifier le code des services ; pousser (Infisical doit d'abord recevoir les nouvelles clés).

</frozen-after-approval>

## Tasks & Acceptance

- [x] `infra/helm/collector` -- instance unique, script d'initialisation, secrets par service, NetworkPolicy
- [x] `docker-compose.acceptance.yml` -- même script et mêmes droits, pour l'éprouver en CI
- [x] `infra/lab` -- adaptation au nouveau chart
- [x] `docs/adr/0032-*`, `README.md`, `docs/plan-remediation.md`, `docs/migration-serveur.md`, README du chart, `AGENTS.md`

**Acceptance Criteria:**
- Le chart shall rendre un seul StatefulSet SQL Server par environnement.
- Aucun pod applicatif shall recevoir `MSSQL_SA_PASSWORD` ni le mot de passe SQL d'un autre service.
- Le pod frontend shall ne recevoir aucun secret.

## Plan Change Log

## Review Triage Log

| Constat | Verdict | Suite | Preuve |
|---|---|---|---|
| Redémarrage : USE échoue pendant la reprise des bases, sans nouvel essai | high | patch | Script lancé une seule fois, sonde jamais verte. Relancé jusqu'au succès |
| Démarrage de plus de 3 min : abandon définitif | high | patch | Même cause, même correction |
| Rotation de sa non appliquée par le script | medium | patch | sa est fixé à la création du volume. Procédure ajoutée à l'ADR 0032 |
| Acceptation : même mot de passe pour sa et les services | medium | patch | Un mot de passe par compte |
| Isolation entre bases jamais testée | medium | patch | Étape CI : collector_catalog doit être refusé sur identity |
| Droits de Chat non exercés en acceptation | low | rejet | Même boucle et mêmes rôles pour tous les services ; ajouter Chat au compose élargit l'environnement |
| Filtre CI : sql-init.sh ne déclenche pas test-acceptance sur PR | medium | patch | Chemin ajouté au filtre backend |
| command du compose passe par l'entrypoint de l'image | low | patch | entrypoint, comme dans le chart |
| La sonde ne vérifie plus SQL Server après initialisation | low | rejet | Aucune sonde auparavant dans le chart ; instance figée non démontrée |
| READ_COMMITTED_SNAPSHOT perdu si arrêt entre deux instructions | low | patch | Condition propre sur sys.databases |
| Commentaires périmés (values.yaml, pipeline.yml) | low | patch | Corrigés |
| Commentaire périmé dans appsettings.Development.json d'Identity | low | defer | Le plan interdit de toucher au code des services |

## Verification

- `helm lint` et `helm template` sur dev, uat et prod, avec contrôle des secrets reçus par pod
- Script SQL : éprouvé par le job `test-acceptance` de la CI
