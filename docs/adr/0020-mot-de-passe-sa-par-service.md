# 0020. Un mot de passe SQL Server « sa » distinct par service

- Statut : Remplacé par [0032](0032-sql-server-unique-par-environnement.md)
- Date : 2026-10-16

## Contexte

Les cinq instances SQL Server sont isolées (voir [0003](0003-sql-server-instance-par-service.md)),
mais elles partageaient un seul `MSSQL_SA_PASSWORD`. Une connection string qui fuyait donnait donc
un accès `sa` aux quatre autres bases, ce qui annulait une partie du bénéfice de l'isolation
(critère grille #2).

## Décision

Chaque service a son propre mot de passe `sa`, sous la clé Infisical `MSSQL_SA_PASSWORD__<service>` :
cinq clés au lieu d'une, lues par `templates/sqlserver/statefulsets.yaml`.

## Conséquences

- La fuite d'un mot de passe ne compromet qu'une instance.
- Les mots de passe varient aussi par environnement, puisque dev, staging et prod sont des scopes
  Infisical séparés.
- Cinq clés de plus à renseigner par environnement (liste dans `infra/helm/collector/README.md`).
