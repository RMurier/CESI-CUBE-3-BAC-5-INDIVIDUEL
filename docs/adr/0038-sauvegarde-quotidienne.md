# 0038. Sauvegarde quotidienne des bases par Airflow

- Statut : Accepté
- Date : 2027-01-02

## Contexte

Les cinq bases d'un environnement sont sur un seul disque. Sa perte effaçait comptes, articles et commandes (L12, criticité 6).
Les autres projets sont déjà sauvegardés par Airflow, avec un ZIP par base gardé sur le serveur Airflow.

## Décision

Reprendre ce principe, sans qu'Airflow se connecte aux bases : elles ne sont joignables que dans le cluster, et une base
n'est lue que par son service.

- Le DAG `collector_db_backup` (02:00 UTC) appelle `GET /internal/backup` sur chaque service et range un ZIP par base et par
  jour. Il garde 31 copies, sur un autre serveur que celui du site.
- Chaque ZIP contient un fichier par table, lus au même instant (isolation `SNAPSHOT`), puis un manifeste écrit en dernier. Une
  copie coupée n'a pas de manifeste : elle est refusée et l'ancienne est gardée.
- La route exige la clé `X-Maintenance-Key` et n'accepte que l'adresse du serveur Airflow.
- Un email de résumé part chaque nuit, **sans pièce jointe** : une copie contient des données personnelles.
- La restauration est une commande du service (`--restore`). Elle remplace tout le contenu en une seule transaction et refuse la
  copie d'un autre service.

Écarté : `BACKUP DATABASE`. Le fichier serait écrit dans le pod SQL Server, et il faudrait donner à Airflow un accès au cluster.

## Conséquences

- On peut perdre jusqu'à 24 h de données.
- La restauration est rejouée par les tests d'intégration à chaque envoi de code, pour les cinq services, avec les droits SQL réels.
- Les copies ne sont pas chiffrées : elles sont lisibles par le seul compte d'Airflow sur son serveur.
- Un compte supprimé (RGPD) reste dans les copies jusqu'à 31 jours. Après une restauration, refaire les suppressions survenues depuis.
- Les cinq bases sont copiées l'une après l'autre : un message envoyé entre deux copies peut manquer dans l'une d'elles.
