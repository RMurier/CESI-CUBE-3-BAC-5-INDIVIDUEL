---
title: 'Sauvegarde quotidienne des bases par Airflow, et restauration'
type: 'feature'
ticket: ''
created: '2027-01-02'
status: built
baseline_revision: 'ad602cadced1025bc44f832a5c4827cc803090bc'
route: 'oneshot'
route_source: 'pinned'
risk: 'high'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Aucune base n'est sauvegardée (L12, criticité 6) : la perte du disque efface comptes, articles et commandes.

**Approach:** Comme dans les autres projets de l'utilisateur (omnia-airflow, porty-airflow) : un DAG quotidien range un ZIP par
base sur le serveur Airflow, garde 31 copies et envoie un email de résumé. Une base n'étant lue que par son service, chaque
service fournit sa propre sauvegarde. Une commande du service restaure une copie.

</frozen-after-approval>

## Acceptance Criteria

- Quand le DAG tourne, chaque environnement et chaque service a son ZIP, vérifié avant d'être gardé, et au plus 31 copies.
- Quand une sauvegarde est incomplète ou échoue, les copies précédentes sont gardées, l'email le dit et le DAG est en échec.
- Quand la clé de maintenance manque ou est fausse, le service ne renvoie aucune donnée.
- Quand une copie est restaurée, les données sont celles du moment de la sauvegarde, photos comprises.
- Quand la copie est celle d'un autre service ou est incomplète, la restauration est refusée et la base reste inchangée.
- L'email ne contient aucune donnée de client : pas de pièce jointe.

## Code Map

- `src/shared/Collector.Backup` (nouveau) : lecture, écriture, route `/internal/backup`, commande `--restore`.
- `Program.cs` et `Dockerfile` des cinq services ; `infra/helm/collector` (routes internes de Chat et Moderation, sql-init).
- `infra/airflow/dags/collector_db_backup.py`.

## Implementation Notes

- Droits du compte de service : lecture, écriture, DDL. `ALLOW_SNAPSHOT_ISOLATION` est donc activé par `sql-init.sh`.
- Les routes internes de Chat et de Moderation n'existent que si `maintenance.allowedCidrs` est renseigné.

## Verification

- `dotnet build src/Collector.sln`, tests unitaires, `helm template`, `bash -n`, `py_compile` ; intégration et acceptation en CI.

## Review Triage Log

Revue rapide du 2027-01-02, toutes les remarques retenues et corrigées :

- Restauration impossible dès qu'un champ facultatif (date, identifiant) est vide : valeur nulle traitée à part.
- Tests de quatre services sans données : chaque service a maintenant au moins une ligne par table, champs vides compris.
- Isolation `SNAPSHOT` pouvant rester sur une connexion du site : connexion à part, hors du pool.
- Réponse 404 comptée comme normale : tolérée seulement avant la première copie.
- Clé absente d'un environnement arrêtant les autres, sans email : clé lue par chaque tâche.
- Mémoire et disque du pod pendant une restauration : lots limités en taille, limite documentée.
- Copie sans table vidant la base : refusée. Table plus récente que la copie : vidée, et affichée avec 0 ligne.
- Repli silencieux vers une lecture non cohérente : la copie échoue.
- Documentation (404/503, routes filtrées, nombre de DAGs) : corrigée.

À vérifier sur le serveur : `/opt/airflow/backups` doit être un volume conservé et accessible en écriture.
