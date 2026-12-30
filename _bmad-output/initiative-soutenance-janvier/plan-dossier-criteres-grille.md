---
title: 'Le dossier couvre les dix critères de la grille'
type: chore
ticket: ''
created: '2026-12-26'
status: in-progress
baseline_revision: '1a3a7f76719fd4f08cab8a9729dbc2100a855010'
route: full
route_source: auto
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
context:
  - AGENTS.md
  - README.md
  - docs/plan-remediation.md
  - _bmad-output/initiative-soutenance-janvier/tickets/epic-dossier-soutenance/epic-dossier-soutenance.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Relu face à la grille, le dossier perd des points sur des livrables absents (protocole d'expérimentation, backlog en user stories) ou inexacts (schémas, indicateurs non mesurés, plan de remédiation peu centré sur la sécurité), alors que le POC existe.

**Approach:** Mener l'expérimentation en bac à sable avec les images et le chart réels, en tirer des mesures, puis compléter `docs/` et corriger le README là où il contredit le code.

**Signal de réussite :** chaque critère de la grille renvoie à un document exact, et chaque chiffre cité vient d'une commande rejouable.

**Approbation :** demande de l'utilisateur du 2026-12-26 (« Fait ce que tu peux faire »), qui vaut accord sur la checklist présentée juste avant ; pas de relecture séparée du plan.

## Boundaries & Constraints

**Always:** chiffres mesurés, avec leur environnement et leur date ; écarts entre labo et dev écrits noir sur blanc ; aucun secret dans le dépôt ; labo isolé dans son namespace.

**Never:** modifier le code applicatif ou le chart déployé ; toucher aux décisions du README §4 et aux documents sources ; pousser sur GitHub ; développer les photos d'article (choix laissé à l'utilisateur).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E1 | Nominal | 50 articles conformes | 50 publiés, délai mesuré | Écart relevé |
| E2 | Consumer arrêté | Moderation à 0, 50 articles | File à 50, puis 50 publiés au retour | Pertes comptées |
| E3 | Broker redémarré | File non vide, pod RabbitMQ recréé | Messages conservés, reconnexion sans redémarrage | Pertes comptées |
| E4 | Broker absent | Soumission sans RabbitMQ | Comportement réel constaté | Limite documentée |
| E5 | Isolation réseau | Frontend vers SQL et RabbitMQ | Connexion refusée | Limite documentée |
| E6 | Charge | k6, 50 utilisateurs, pod supprimé au palier | p95, erreurs et réplicas mesurés | Seuil dépassé rapporté tel quel |

</frozen-after-approval>

## Code Map

- `infra/helm/collector` -- chart réel, réutilisé tel quel avec `values-dev.yaml` ; `infisical.enabled=false` suffit à retirer Infisical
- `docker-compose.acceptance.yml` -- précédent : une seule instance SQL pour toutes les bases, faute de mémoire
- `src/tests/Collector.Acceptance.Tests/AdminBootstrap.cs` -- obtention d'un admin par le lien de confirmation lu dans les logs de Notification
- `src/shared/Collector.Messaging/RabbitMqEventBus.cs` -- publication sans confirmation du broker, après l'écriture en base (`Catalog.Api/Program.cs`)
- `load-tests/catalog-read.js` -- profil du seuil p95, à ne pas modifier
- `README.md` §5 à §9, §10.1, « Limites connues » -- passages à corriger

## Tasks & Acceptance

**Execution:**
- [ ] `infra/lab/` -- déployer le chart réel sur un K3s local, jouer E1 à E6, tout supprimer -- expérimentation rejouable
- [x] `docs/experimentation.md` -- protocole, résultats, difficultés, limites, décision -- critère 1
- [x] `docs/backlog.md` -- exigences reformulées, user stories et critères d'acceptation reliés aux tests -- critère 3
- [x] `docs/plan-remediation.md` -- risques de sécurité cotés (probabilité, impact) et reliés aux preuves -- critère 8
- [x] `README.md` -- schémas, cycle DevSecOps, parties prenantes des tests, indicateurs mesurés, passages périmés -- critères 2, 4, 6, 7
- [x] `src/frontend/web/README.md` -- remplacer le modèle create-next-app -- critère 2
- [x] `.github/workflows/pipeline.yml` -- mesurer et borner le ratio de dette -- critère 6

**Acceptance Criteria:**
- Chaque résultat de `docs/experimentation.md` shall être produit par un script de `infra/lab/`.
- Chaque critère d'acceptation du backlog shall citer le test qui le prouve, ou dire qu'il n'est pas couvert.
- Les schémas du README shall nommer tous les jobs du pipeline et tous les composants déployés.
- IF le ratio de dette dépasse 5 %, THEN le job Sonar shall échouer.

## Implementation Notes

## Plan Change Log

- 2026-12-27, écart subi : images du labo corrompues par un arrêt de WSL et disque `C:` presque plein, donc aucun nouveau téléchargement. Docker Desktop exclu à la demande de l'utilisateur.
  - E1 à E4 joués au niveau de la messagerie (`infra/lab/BrokerLab`, scénarios S1 à S5), sans les API ni SQL Server.
  - E5 joué pour RabbitMQ seulement ; isolation SQL non testée.
  - E6 (k6, HPA, p95) non joué : la tâche `infra/lab/` reste ouverte, comme le mode complet de `up.sh`.
  - Revue par sous-agent non lancée : relecture faite par l'implémenteur.

## Review Triage Log

## Verification

**Commands:**
- `bash -n infra/lab/*.sh` -- expected: aucune erreur
- `helm lint infra/helm/collector -f infra/helm/collector/values-dev.yaml` -- expected: 0 échec
- `git diff --stat 1a3a7f7 -- src/services src/shared infra/helm '*.pdf' '*.xlsx'` -- expected: vide
