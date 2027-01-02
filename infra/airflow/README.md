# Airflow : traitements récurrents Collector.shop

Ce dossier **ne déploie pas Airflow** : il contient les DAGs Collector et leur déploiement sur tes instances
existantes (même serveur, deux instances : `/opt/airflow-dev` et `/opt/airflow-prod`, comme `omnia-airflow` et `porty-airflow`).

| Instance Airflow | Déclencheur → déploiement | Environnements Collector pilotés |
|---|---|---|
| `dev.airflow.romainmurier.com` (`/opt/airflow-dev/dags`) | push `develop` **ou** push `master` | `dev` **et** `uat` |
| `airflow.romainmurier.com` (`/opt/airflow-prod/dags`) | publication d'une **release** (tag depuis master) | `prod` |

dev et uat (« qualif ») partagent donc la même instance, **sans dupliquer aucun DAG** : chaque DAG existe en un seul
exemplaire et crée une tâche par environnement (dynamic task mapping, `.expand(env=...)`). La liste des environnements
vient de `environments/dev.json`, déposé sur le serveur sous le nom `collector_environments.json`. Dans l'interface Airflow,
un run de `collector_expire_pending_orders` affiche donc `expire_pending_orders [dev]` et `expire_pending_orders [uat]` : un échec
sur uat n'empêche pas dev (et inversement) et chacun a ses propres logs et retries. Ajouter un environnement = une ligne dans le
JSON, pas un nouveau DAG. L'instance prod charge `prod.json` et ne peut atteindre ni dev ni uat. Les pushes `develop` et `master`
déploient tous deux sur cette instance dev partagée : le dernier push l'emporte (en flux normal develop -> master, master est en
retard sur develop ; les DAGs de dev sont alors remplacés par ceux poussés via master jusqu'au prochain push sur develop).

## Fichiers (convention des dépôts `{app}-airflow`)

Même convention qu'`omnia-airflow` et `porty-airflow` (voir leur `CLAUDE.md`) : fichiers **à plat** dans `dags/`, tous préfixés
`collector_` pour ne jamais écraser un fichier d'un autre projet.

| Fichier sur le serveur | Rôle |
|---|---|
| `collector_config.py` | Config partagée : `TAGS`, `DEFAULT_ARGS`, `DAG_DEFAULTS` (mêmes valeurs que les autres projets), lecture des environnements, appel des endpoints |
| `collector_expire_pending_orders.py` | DAG `collector_expire_pending_orders` |
| `collector_purge_refresh_tokens.py` | DAG `collector_purge_refresh_tokens` |
| `collector_commission_report.py` | DAG `collector_commission_report` |
| `collector_purge_confirmation_tokens.py` | DAG `collector_purge_confirmation_tokens` |
| `collector_purge_password_reset_tokens.py` | DAG `collector_purge_password_reset_tokens` |
| `collector_send_notification_digests.py` | DAG `collector_send_notification_digests` |
| `collector_db_backup.py` | DAG `collector_db_backup` |
| `collector_release.json` | Marqueur de release (SHA court) écrit par le déploiement ; repris en tag `release:<sha>` de chaque DAG |
| `collector_environments.json` | Environnements pilotés par l'instance (copié depuis `environments/<instance>.json`) |

Un fichier par DAG, id du DAG = nom du fichier (vérifié au déploiement). Pas de `MSSQL_CONN_ID` : ces DAGs n'accèdent à aucune base.
Les horaires (cron) sont en UTC, comme pour les autres DAGs.

## DAGs

| DAG | Fréquence | Effet |
|---|---|---|
| `collector_expire_pending_orders` | toutes les 15 min | Annule les commandes `Pending` de plus de 35 min (filet de sécurité si le webhook Stripe d'expiration est perdu) |
| `collector_purge_refresh_tokens` | tous les jours 03:00 UTC | Supprime les refresh tokens expirés / révoqués depuis > 30 j |
| `collector_commission_report` | tous les jours 01:00 UTC | Rapprochement : commissions encaissées la veille (log + XCom) |
| `collector_purge_confirmation_tokens` | tous les jours 03:00 UTC | Supprime les jetons de confirmation d'email expirés (48 h de validité) |
| `collector_purge_password_reset_tokens` | tous les jours 03:00 UTC | Supprime les liens « mot de passe oublié » expirés (15 min de validité) |
| `collector_send_notification_digests` | tous les jours 06:00 UTC | Envoie le résumé quotidien des notifications aux personnes qui l'ont choisi ; ignoré (« skipped ») sur un environnement qui n'a pas encore cette version |
| `collector_db_backup` | tous les jours 02:00 UTC | Sauvegarde les cinq bases de chaque environnement (voir plus bas) |

## CI/CD

`pipeline.yml`, job `deploy-airflow` : il tourne **en parallèle** de `deploy-dev` / `deploy-uat` / `deploy-prod`, avec les mêmes
conditions de déclenchement qu'eux (tous les tests et scans verts côté push ; mêmes environnements GitHub :
push develop -> `dev`, push master -> `uat`, release publiée -> `production`, donc approbation du reviewer). Il exécute
`infra/airflow/deploy-dags.sh <dev|prod>` (`prod` sur une release, sinon `dev`) qui :
1. vérifie : syntaxe Python, id de DAG = nom de fichier, JSON valide, URLs en https ;
2. envoie les fichiers `collector_*` en SSH (`tar`) à la racine de `dags/` ;
3. supprime sur le serveur les `collector_*` qui ne sont plus dans le dépôt (DAG renommé/supprimé), **uniquement ce préfixe** :
   aucun fichier d'omnia, de porty ou d'un autre projet n'est jamais écrit ni supprimé.

Les DAGs ne sont pas déployés après l'API : si un DAG tourne avant que l'endpoint `/internal/*` qu'il appelle soit déployé, la tâche
échoue (404) puis est relancée (2 retries, 5 min d'écart, voir `collector_config.py`), ce qui couvre l'écart habituel.

### Versions de DAG
Airflow 3 ne crée une version (v1, v2, ...) que si le DAG sérialisé change. Chaque déploiement écrit donc un
`collector_release.json` (SHA court) que `collector_config.py` ajoute aux tags (`release:<sha>`) : chaque déploiement
= une nouvelle version de chaque DAG, sans rien remplacer (les runs passés gardent leur version, visible dans l'onglet *Details*).

### Secrets de repo GitHub à créer
| Secret | Valeur |
|---|---|
| `AIRFLOW_SSH_HOST` / `AIRFLOW_SSH_USER` / `AIRFLOW_SSH_PASSWORD` | mêmes valeurs que `SERVER_HOST` / `SERVER_USER` / `SERVER_PASSWORD` de `omnia-airflow`. Un seul hôte (`airflow.romainmurier.com`) pour les deux instances, qui sont sur le même VPS : c'est le **dossier** de destination (`/opt/airflow-dev/dags` ou `/opt/airflow-prod/dags`) qui choisit l'instance, pas l'hôte |
| `AIRFLOW_SSH_KNOWN_HOSTS` *(recommandé)* | sortie de `ssh-keyscan -t ed25519 <host>` : sans lui l'empreinte du serveur n'est pas vérifiée (warning dans le job) |

### Secrets Airflow (Admin > Variables, sur chaque instance, jamais dans le dépôt)
Une clé par environnement, **même valeur** que `Maintenance__ApiKey` dans le scope Infisical correspondant
(attention : l'environnement `uat` utilise le scope Infisical `staging`) :
`collector_dev_maintenance_key`, `collector_uat_maintenance_key` (instance dev) ; `collector_prod_maintenance_key` (instance prod).
Générer : `openssl rand -base64 32 | tr -d '\n'`.

Pour l'email de résumé des sauvegardes : `smtp_host`, `smtp_port`, `smtp_user`, `smtp_password`, `smtp_from`, les mêmes que les
autres DAGs de sauvegarde. Facultatif : `collector_backup_dir`.

## Sauvegarde et restauration (ADR 0038)

Les copies sont dans `/opt/airflow/backups/collector/<env>/<service>/`, 31 par base. Elles contiennent des données personnelles :
ne pas les envoyer par email ni les copier sur un poste.

Restaurer **remplace tout le contenu** de la base du service. Sur le serveur du site, avec la copie récupérée du serveur Airflow :

```bash
kubectl -n collector-dev exec -i deploy/collector-catalog -- dotnet Catalog.Api.dll --restore < catalog_20270103_020000.zip
```

Mêmes commandes pour `identity`, `chat`, `notification` et `moderation` (`Identity.Api.dll`, ...). Une copie incomplète ou d'un autre
service est refusée, et la base reste comme avant. Après un vrai sinistre, restaurer les cinq bases de la même nuit.
La commande s'exécute dans le pod du service et passe par son `/tmp` : pour une copie de plus de 150 Mo, relever d'abord ses limites
`memory` et `ephemeral-storage`.

## Cohabitation avec omnia-airflow et porty-airflow

Le préfixe `collector_` garantit l'absence de collision de noms avec `omnia_*` / `porty_*`. Leurs workflows ne font que
`tar xzf` (sans vider le dossier), donc ils n'effacent pas les fichiers Collector. À l'inverse, un DAG renommé ou supprimé chez eux
reste sur le serveur jusqu'à suppression manuelle (ex. l'ancien `config.py` d'omnia, renommé `omnia_config.py`).

## Sécurité

Les endpoints `/internal/*` passent par Traefik comme le reste de l'API :
- ils exigent la clé `X-Maintenance-Key` (comparaison à temps constant) et sont **désactivés (404, ou 503 pour les sauvegardes et les résumés) tant que
  `Maintenance__ApiKey` n'est pas défini** ;
- en plus, les serveurs Airflow ayant des IP fixes, tu peux les rendre **injoignables pour tout autre** :
  renseigne leurs IP publiques dans `maintenance.allowedCidrs` (`values-dev.yaml` / `values-prod.yaml`), par exemple
  `maintenance: { allowedCidrs: ["<ip-airflow>/32"] }`. Le chart crée alors un middleware Traefik `ipAllowList`
  sur la route `/internal` de chaque service (celles de Chat et de Moderation n'existent que dans ce cas). Prérequis : Traefik v3 (`kubectl -n kube-system get deploy traefik -o jsonpath='{.spec.template.spec.containers[0].image}'`)
  et que Traefik voie la vraie IP source (`externalTrafficPolicy: Local`, voir `docs/migration-serveur.md`), sinon toutes les tâches échouent en 403.
