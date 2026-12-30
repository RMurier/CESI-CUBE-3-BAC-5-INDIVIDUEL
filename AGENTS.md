<!-- bmad:context -->
<!-- Verified 2026-12-04 against 1a13bbe. Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## Collector.shop

POC de marketplace d'objets de collection, réalisé pour l'évaluation CESI « Superviser et assurer le développement » (solo, rôle de Lead Developer). Microservices ASP.NET Core / .NET 10 avec un SQL Server par environnement (une base et un utilisateur par service), RabbitMQ, frontend Next.js 16, déploiement Helm sur K3s (OVH). `README.md` est le document de pilotage : contexte métier, décisions actées (section 4), questions ouvertes (section 12) et feuille de route (section 12.1). La sortie de planification BMAD va dans `_bmad-output/`.

## Policy

- Ne jamais remettre en cause une décision de la section 4 du `README.md` sans poser la question d'abord ; elles ont toutes été validées explicitement.
- Ne jamais modifier les documents sources à la racine (`*.pdf`, `Grille_eval_*.xlsx`).
- Aucun secret dans le dépôt (ni `.env` commité) : secrets applicatifs dans Infisical, secrets CI/CD dans les secrets GitHub du dépôt.
- Branches : `develop` déploie dev, `master` déploie uat, une release taguée depuis `master` déploie prod. Travailler sur `develop`.
- Un service ne lit jamais la base d'un autre service : passer par son API ou par un événement RabbitMQ (`src/shared/Collector.Contracts`).
- Aucun branchement sur l'environnement dans le code (`if env == "prod"`) : tout ce qui varie entre dev/uat/prod vient de variables d'environnement (ConfigMap et Secret dans `infra/helm/collector`).

## Where things are

- Services : `src/services/<Service>/<Service>.Api` (Catalog, Chat, Identity, Moderation, Notification), avec leurs tests dans `<Service>.Api.Tests` ; solution : `src/Collector.sln`.
- Briques partagées : `src/shared/` (Contracts, Messaging, Observability, Testing) ; propriétés MSBuild communes et pins de CVE dans `src/Directory.Build.props`.
- Tâches planifiées : DAGs Airflow dans `infra/airflow/dags/` (un fichier par DAG, préfixe `collector_`), qui appellent les endpoints `/internal/*` des services protégés par `X-Maintenance-Key` ; pas de scheduler dans les services.
- Dans `src/frontend/web/` : Next.js 16 a des API différentes de tes données d'entraînement ; lire le guide concerné dans `src/frontend/web/node_modules/next/dist/docs/` avant d'écrire du code. Le bloc `nextjs-agent-rules` de `src/frontend/web/AGENTS.md` est régénéré par `next dev` : le committer, ne pas le supprimer.
- CI/CD : un seul workflow, `.github/workflows/pipeline.yml`.

## Running and verifying

- Taguer chaque classe de test `[Trait("Category", "Unit")]`, `[Trait("Category", "Integration")]` ou `[Trait("Category", "Acceptance")]` : la CI filtre sur ces catégories, un test sans trait n'y tourne jamais.
- Les tests `Acceptance` (`src/tests/Collector.Acceptance.Tests`) visent les vraies images : exporter `ACCEPTANCE_SQL_PASSWORD` (mot de passe SQL éphémère, jamais en clair dans le compose : Sonar bloque), lancer `docker compose -f docker-compose.acceptance.yml up -d --build --wait`, puis `dotnet test src/Collector.sln --filter "Category=Acceptance"`. Sonar les exclut (`Category!=Acceptance`).
- Les tests d'intégration démarrent un SQL Server par projet via Testcontainers (Docker requis, environ 2 Go chacun) : lancer `dotnet test src/Collector.sln --filter "Category=Integration" --settings .runsettings` pour les sérialiser.
- Builder une image .NET depuis la racine : `docker build -f src/services/<X>/<X>.Api/Dockerfile .`, jamais depuis le dossier du service (le Dockerfile copie `global.json`, `src/Directory.Build.props` et `src/shared/*`).
- La CI bloque sur le Quality Gate Sonar, les paquets NuGet vulnérables High/Critical, `npm audit --omit=dev --audit-level=high` et le scan Trivy des images.

## Conventions that differ from defaults

- Pas de migrations EF Core : le schéma est créé par `EnsureCreated`, qui ne fait rien sur une base existante. Une table ou une colonne ajoutée à un service déjà déployé doit aussi être ajoutée en SQL idempotent dans `<Service>.Api/Infrastructure/<Service>SchemaUpgrades.cs` (à créer sur le modèle de Catalog/Identity si absent).
- Typer explicitement : pas de `var` en C#, annotations de type explicites en TypeScript, dans tout code nouveau ou modifié (sans réécrire le code existant non touché).
- Commits : Conventional Commits en français, avec un scope (`fix(airflow): …`, `feat(catalog): …`).

## Known pitfalls

- Fins de ligne LF partout (imposé par `.gitattributes`) : des éditions sous Windows ont déjà basculé des fichiers en CRLF, ce qui a cassé `deploy-dags.sh` (grep ancré en fin de ligne) et `ingressroute.yaml`. Ne pas écrire de CRLF.
- Quand un projet référence un nouveau projet `src/shared/*`, ajouter le `COPY` de son `.csproj` (avant le `restore`) dans les Dockerfiles concernés : oublié deux fois, ce qui a cassé le build d'image.

<!-- /bmad:context -->
