# 0003. Une instance SQL Server par service

- Statut : Remplacé par [0032](0032-sql-server-unique-par-environnement.md)
- Date : 2026-10-11

## Contexte

Le critère grille #2 valorise le découpage des microservices. Une base par service a d'abord été
retenue, puis précisée le même jour : une base ou un schéma sur une instance partagée laisse les
services liés par les pannes et les ressources de cette instance (journal §13, 2026-10-11).

## Décision

**SQL Server uniquement**, avec **une instance SQL Server distincte par service** : un StatefulSet
K8s dédié pour chacun des cinq services. Aucun service ne lit la base d'un autre : il passe par son
API ou par un événement RabbitMQ.

## Conséquences

- Isolation totale des pannes et des ressources entre services ; une NetworkPolicy réserve chaque
  instance à son seul service (section 8).
- Consommation mémoire plus élevée sur le cluster : cinq instances SQL Server par environnement.
- Pas de persistance polyglotte : un seul moteur à opérer et à sauvegarder.
- Le schéma est créé par `EnsureCreated` ; une évolution de schéma sur une base existante passe par
  un SQL idempotent (`<Service>SchemaUpgrades`), en attendant de vraies migrations EF Core.
- Le mot de passe `sa` est distinct par instance (voir [0020](0020-mot-de-passe-sa-par-service.md)).
