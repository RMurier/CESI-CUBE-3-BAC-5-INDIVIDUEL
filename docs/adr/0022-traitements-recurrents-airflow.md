# 0022. Traitements récurrents par l'Airflow existant

- Statut : Accepté
- Date : 2026-10-20

## Contexte

Certaines tâches doivent tourner périodiquement : expirer les commandes `Pending`, purger les
refresh tokens, produire un rapport de commissions. L'utilisateur opère déjà deux instances
Airflow (`/opt/airflow-dev`, `/opt/airflow-prod`), alimentées par d'autres projets (omnia, porty)
selon une convention de dépôt `{app}-airflow`.

## Décision

- Aucun scheduler dans les services : ils exposent des endpoints `/internal/*` protégés par
  `X-Maintenance-Key` (404 si la clé est absente), appelés par des DAGs.
- Trois DAGs au départ : `collector_expire_pending_orders`, `collector_purge_refresh_tokens`,
  `collector_commission_report`.
- Convention des autres dépôts : fichiers à plat préfixés `collector_`, un fichier par DAG.
- dev **et** uat partagent l'instance dev, une tâche par environnement (`expand`) ; la prod est sur
  `/opt/airflow-prod`.

## Conséquences

- Aucune nouvelle instance Airflow à opérer.
- Un fichier par DAG couvre deux environnements ; le préfixe évite toute collision avec omnia et
  porty, et `deploy-dags.sh` n'écrit et ne supprime que les fichiers `collector_*`.
- L'instance dev ne peut pas atteindre la prod.
- Une clé `Maintenance__ApiKey` par environnement, à saisir dans Infisical et dans la Variable
  Airflow correspondante.
- Le mécanisme est réutilisé ensuite (`/internal/users/{id}/email`,
  `collector_purge_confirmation_tokens`).
