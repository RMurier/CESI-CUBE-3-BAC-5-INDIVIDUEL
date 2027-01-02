# Architecture Decision Records

Un ADR par ligne du tableau « Décisions d'architecture actées » du [README](../../README.md#4-décisions-darchitecture-actées)
(section 4), dans l'ordre du tableau, au format de Michael Nygard : statut, date, puis Contexte,
Décision et Conséquences. Le tableau du README reste la référence ; ces fichiers en détaillent le
contexte et les conséquences, tirés du README (sections 5 à 13) et du code.

| N° | Titre | Date | Statut |
|---|---|---|---|
| [0001](0001-backend-csharp-dotnet.md) | [Backend en C# / .NET uniquement, en microservices](0001-backend-csharp-dotnet.md) | 2026-10-11 | Accepté |
| [0002](0002-frontend-nextjs.md) | [Frontend Next.js (React), SPA complet](0002-frontend-nextjs.md) | 2026-10-11 | Accepté |
| [0003](0003-sql-server-instance-par-service.md) | [Une instance SQL Server par service](0003-sql-server-instance-par-service.md) | 2026-10-11 | Remplacé par [0032](0032-sql-server-unique-par-environnement.md) |
| [0004](0004-authentification-jwt-maison.md) | [Authentification par JWT maison (pas Keycloak)](0004-authentification-jwt-maison.md) | 2026-10-11 | Accepté |
| [0005](0005-message-broker-rabbitmq.md) | [RabbitMQ comme message broker](0005-message-broker-rabbitmq.md) | 2026-10-11 | Accepté |
| [0006](0006-ci-cd-github-actions.md) | [CI/CD sur GitHub et GitHub Actions](0006-ci-cd-github-actions.md) | 2026-10-11 | Accepté |
| [0007](0007-sonarqube-auto-heberge.md) | [SonarQube auto-hébergé pour la qualité de code](0007-sonarqube-auto-heberge.md) | 2026-10-11 | Accepté |
| [0008](0008-orchestration-k3s.md) | [Orchestration par K3s sur un serveur déjà provisionné](0008-orchestration-k3s.md) | 2026-10-11 | Accepté |
| [0009](0009-traefik-sans-gateway-applicatif.md) | [Traefik en entrée réseau, sans gateway applicatif](0009-traefik-sans-gateway-applicatif.md) | 2026-10-11 | Accepté |
| [0010](0010-trois-environnements.md) | [Trois environnements : dev, uat, prod](0010-trois-environnements.md) | 2026-10-11 | Accepté |
| [0011](0011-secrets-infisical.md) | [Secrets gérés par Infisical](0011-secrets-infisical.md) | 2026-10-11 | Accepté |
| [0012](0012-dotnet-10-lts.md) | [.NET 10 (LTS)](0012-dotnet-10-lts.md) | 2026-10-11 | Accepté |
| [0013](0013-observabilite-logs-omnia.md) | [Logs et alertes applicatives dans Omnia](0013-observabilite-logs-omnia.md) | 2026-10-11 | Accepté |
| [0014](0014-observabilite-metriques-prometheus-grafana.md) | [Métriques avec Prometheus et Grafana](0014-observabilite-metriques-prometheus-grafana.md) | 2026-10-11 | Accepté |
| [0015](0015-load-testing-k6.md) | [Tests de charge avec k6](0015-load-testing-k6.md) | 2026-10-19 | Accepté |
| [0016](0016-strategie-de-branches.md) | [Stratégie de branches : develop, uat, master](0016-strategie-de-branches.md) | 2026-10-14 | Remplacé par [0017](0017-strategie-de-branches-revisee.md) |
| [0017](0017-strategie-de-branches-revisee.md) | [Stratégie de branches révisée : develop, master, release](0017-strategie-de-branches-revisee.md) | 2026-10-20 | Accepté |
| [0018](0018-nom-de-domaine.md) | [Nom de domaine romainmurier.com](0018-nom-de-domaine.md) | 2026-10-14 | Accepté |
| [0019](0019-separation-des-secrets.md) | [Séparation des secrets entre GitHub et Infisical](0019-separation-des-secrets.md) | 2026-10-15 | Accepté |
| [0020](0020-mot-de-passe-sa-par-service.md) | [Un mot de passe SQL Server « sa » distinct par service](0020-mot-de-passe-sa-par-service.md) | 2026-10-16 | Remplacé par [0032](0032-sql-server-unique-par-environnement.md) |
| [0021](0021-paiement-stripe-connect.md) | [Paiement sur le site avec Stripe Connect](0021-paiement-stripe-connect.md) | 2026-10-20 | Accepté |
| [0022](0022-traitements-recurrents-airflow.md) | [Traitements récurrents par l'Airflow existant](0022-traitements-recurrents-airflow.md) | 2026-10-20 | Accepté |
| [0023](0023-stack-de-monitoring.md) | [Stack de monitoring minimale dans un namespace partagé](0023-stack-de-monitoring.md) | 2026-10-20 | Accepté |
| [0024](0024-deploiements-annexes.md) | [Déploiements annexes en parallèle de l'application](0024-deploiements-annexes.md) | 2026-10-20 | Accepté |
| [0025](0025-interface-de-test-de-charge.md) | [Interface locale de test de charge](0025-interface-de-test-de-charge.md) | 2026-10-20 | Accepté |
| [0026](0026-licence-sql-server-developer.md) | [Édition Developer de SQL Server conservée en prod](0026-licence-sql-server-developer.md) | 2026-10-24 | Accepté |
| [0027](0027-cors-frontend-uat-prod.md) | [CORS frontend uat et prod non traité dans les fichiers de développement](0027-cors-frontend-uat-prod.md) | 2026-10-24 | Accepté |
| [0028](0028-email-transactionnel-smtp-ovh.md) | [Email transactionnel par SMTP OVH](0028-email-transactionnel-smtp-ovh.md) | 2026-10-24 | Accepté |
| [0029](0029-confirmation-email.md) | [Confirmation d'email par flux événementiel](0029-confirmation-email.md) | 2026-10-24 | Accepté |
| [0030](0030-convention-de-commits.md) | [Conventional Commits en français, avec un scope](0030-convention-de-commits.md) | 2026-12-04 | Accepté |
| [0031](0031-back-office-admin.md) | [Back-office admin dans le frontend existant](0031-back-office-admin.md) | 2026-12-04 | Accepté |
| [0032](0032-sql-server-unique-par-environnement.md) | [Une instance SQL Server par environnement, un utilisateur par service](0032-sql-server-unique-par-environnement.md) | 2026-12-27 | Accepté |
| [0033](0033-articles-sans-boutique.md) | [Des articles, sans boutique à l'écran](0033-articles-sans-boutique.md) | 2026-12-31 | Accepté |
| [0034](0034-donnees-personnelles.md) | [Données personnelles : copie et suppression](0034-donnees-personnelles.md) | 2026-12-31 | Accepté |
| [0035](0035-mot-de-passe-oublie.md) | [Mot de passe oublié : lien de 15 minutes par email](0035-mot-de-passe-oublie.md) | 2026-12-31 | Accepté |
| [0036](0036-site-en-francais-et-en-anglais.md) | [Site en français et en anglais, sans dépendance](0036-site-en-francais-et-en-anglais.md) | 2027-01-01 | Accepté |
| [0037](0037-moderation-automatique-photos.md) | [Contrôle automatique des articles, photos comprises](0037-moderation-automatique-photos.md) | 2027-01-02 | Accepté |
| [0038](0038-sauvegarde-quotidienne.md) | [Sauvegarde quotidienne des bases par Airflow](0038-sauvegarde-quotidienne.md) | 2027-01-02 | Accepté |
