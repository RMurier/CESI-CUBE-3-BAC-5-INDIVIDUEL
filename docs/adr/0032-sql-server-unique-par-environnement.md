# 0032. Une instance SQL Server par environnement, un utilisateur par service

- Statut : Accepté
- Remplace [0003](0003-sql-server-instance-par-service.md) et [0020](0020-mot-de-passe-sa-par-service.md)
- Date : 2026-12-27

## Contexte

[0003](0003-sql-server-instance-par-service.md) donnait à chaque service sa propre instance SQL Server :
cinq par environnement, quinze au total, soit 15 Gi de mémoire réservée sur un seul serveur. Les services s'y
connectaient avec `sa`. De plus, chaque pod recevait le Secret entier, donc les cinq mots de passe.

## Décision

- **Une instance SQL Server par environnement** (`collector-sql`), avec **une base par service**.
- **Un utilisateur SQL par service**, `collector_<service>`, limité à sa base : lecture, écriture et création de
  tables (nécessaire à `EnsureCreated`). `sa` ne sert qu'à l'initialisation, dans le pod SQL Server.
- **Chaque pod ne reçoit que ses propres secrets** (`services.<nom>.secrets` dans `values.yaml`).
- Bases et utilisateurs sont créés par `files/sql-init.sh`, rejoué à chaque démarrage. Les tests d'acceptation
  utilisent le même script.

La règle « un service ne lit jamais la base d'un autre » ne change pas : les droits SQL la font respecter.

## Conséquences

- Trois instances au lieu de quinze : 6 Gi de mémoire réservée au lieu de 15 Gi.
- La fuite du mot de passe d'un service ne donne accès qu'à sa base, sans droit d'administration.
- **L'instance devient un point de panne unique** pour son environnement, et ses ressources sont partagées : une
  requête lourde d'un service peut ralentir les autres.
- Six clés SQL par environnement dans Infisical, au lieu de dix.
- Le mot de passe d'un service, changé dans Infisical, s'applique après redémarrage de `collector-sql`, puis du service.
- Celui de `sa` est fixé à la création du volume. Pour le changer : `ALTER LOGIN sa` dans l'instance d'abord,
  Infisical ensuite. Dans l'autre ordre, `collector-sql` ne redevient pas disponible.
- `docker-compose.yml`, réservé au développement local, garde une instance par service.
