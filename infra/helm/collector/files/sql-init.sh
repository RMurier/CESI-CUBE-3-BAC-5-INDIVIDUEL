#!/bin/bash
# Prépare l'instance SQL Server d'un environnement : une base et un utilisateur par service.
# Lancé à chaque démarrage à côté de sqlservr, par le chart (templates/sqlserver.yaml) et par
# docker-compose.acceptance.yml, qui le relancent jusqu'à ce qu'il réussisse : au redémarrage, SQL Server
# accepte les connexions avant d'avoir rouvert toutes les bases. Idempotent : le mot de passe changé d'un
# service s'applique au redémarrage (pas celui de `sa`, voir l'ADR 0032).
#
#   MSSQL_SA_PASSWORD          administrateur de l'instance, jamais transmis aux services
#   SQL_SERVICES               services à préparer, séparés par des espaces
#   MSSQL_PASSWORD__<service>  mot de passe de l'utilisateur collector_<service>
set -euo pipefail

export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
# -x : pas de substitution $(...) dans les mots de passe. -b : une erreur SQL arrête le script.
sql() { /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -x "$@"; }

error="$(sql -Q "SELECT 1" 2>&1)" || { echo "sql-init : connexion impossible, nouvel essai. $error" >&2; exit 1; }

for service in $SQL_SERVICES; do
  variable="MSSQL_PASSWORD__$service"
  password="${!variable:?sql-init : $variable manquant}"
  password="${password//\'/\'\'}"

  # Droits limités à sa base : lire, écrire, et créer ses tables (EnsureCreated au démarrage du service).
  # Le mot de passe passe par l'entrée standard, donc hors de la liste des processus.
  sql <<SQL
IF DB_ID(N'$service') IS NULL
    CREATE DATABASE [$service];
GO
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'$service' AND is_read_committed_snapshot_on = 0)
    ALTER DATABASE [$service] SET READ_COMMITTED_SNAPSHOT ON;
GO
-- La sauvegarde quotidienne lit toutes les tables au même instant, sans bloquer le site.
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'$service' AND snapshot_isolation_state = 0)
    ALTER DATABASE [$service] SET ALLOW_SNAPSHOT_ISOLATION ON;
GO
IF SUSER_ID(N'collector_$service') IS NULL
    CREATE LOGIN [collector_$service] WITH PASSWORD = N'$password', DEFAULT_DATABASE = [$service];
ELSE
    ALTER LOGIN [collector_$service] WITH PASSWORD = N'$password';
GO
USE [$service];
IF USER_ID(N'collector_$service') IS NULL
    CREATE USER [collector_$service] FOR LOGIN [collector_$service];
ALTER ROLE db_datareader ADD MEMBER [collector_$service];
ALTER ROLE db_datawriter ADD MEMBER [collector_$service];
ALTER ROLE db_ddladmin ADD MEMBER [collector_$service];
GO
SQL
  echo "sql-init : base et utilisateur de $service prêts."
done

# Lu par la sonde de disponibilité : l'instance n'est prête qu'une fois tous les services préparés.
touch /tmp/sql-init-done
