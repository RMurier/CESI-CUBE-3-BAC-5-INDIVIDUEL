# Cartographie des compétences et actions de formation

Phase 1.1.3 des consignes, critère 9 de la grille : compétences recensées, expertises à acquérir
identifiées, au moins une action de formation concrète.

## Équipe

Une équipe IT toute récente : le Lead Dev et deux développeurs confirmés (5 ans d'expérience).

> **Niveaux estimés, pas mesurés.** Le sujet ne décrit pas les compétences des deux développeurs : leurs
> niveaux sont une hypothèse (un profil plutôt backend, un profil plutôt frontend, typiques de 5 ans
> d'expérience en ESN). Ceux du Lead s'appuient sur ce qu'il a réalisé dans le POC. Un entretien
> individuel les confirmera à l'arrivée de l'équipe.

## Échelle

| Niveau | Signification |
|---|---|
| 0 | Jamais pratiqué |
| 1 | Connaît les bases, a besoin d'aide |
| 2 | Autonome |
| 3 | Peut l'enseigner aux autres |

## Matrice

| Compétence (brique du projet) | Lead Dev | Dev confirmé A (backend) | Dev confirmé B (frontend) | Personnes ≥ 2 |
|---|---|---|---|---|
| Backend ASP.NET Core / .NET 10 | 3 | 2 | 1 | 2 |
| EF Core et SQL Server | 2 | 2 | 1 | 2 |
| Messagerie RabbitMQ (événements, idempotence) | 2 | 1 | 0 | **1** |
| Frontend Next.js / React / TypeScript | 2 | 1 | 2 | 2 |
| Accessibilité (axe-core, RGAA) | 1 | 0 | 1 | **0** |
| Sécurité applicative (OWASP, JWT, contrôle d'accès) | 2 | 1 | 1 | **1** |
| Kubernetes, Helm, k3s | 2 | 0 | 0 | **1** |
| CI/CD GitHub Actions | 3 | 1 | 1 | **1** |
| DevSecOps (SonarQube, Trivy, Dependabot, SBOM) | 2 | 1 | 1 | **1** |
| Observabilité (Prometheus, Grafana, logs Omnia) | 2 | 1 | 0 | **1** |
| Tests automatisés (xUnit, Testcontainers, Jest, k6) | 2 | 2 | 1 | 2 |
| Paiement Stripe (webhooks signés) | 2 | 1 | 0 | **1** |
| Orchestration Airflow | 1 | 0 | 0 | **0** |

## Lecture

Une ligne où une seule personne atteint le niveau 2 dépend de cette personne : si elle est absente,
personne ne sait intervenir. La matrice montre deux manques de ce type qui ont déjà causé un incident
réel pendant le POC :

- **Sécurité applicative** : les endpoints Notification ne demandaient aucune authentification et
  chacun pouvait lire les notifications des autres (contrôle d'accès défaillant, A01 de l'OWASP Top 10).
  La revue de code ne l'avait pas vu.
- **Kubernetes** : des pods SQL Server d'uat ne pouvaient plus être placés (`FailedScheduling`), parce que
  le scheduler réserve selon les `requests` et non selon l'usage réel (voir le
  [plan de remédiation](plan-remediation.md), L8).

Les autres lignes en gras (CI/CD, DevSecOps, observabilité, RabbitMQ, Stripe, Airflow, accessibilité) se
transmettent au fil de l'eau : binômage sur les tickets qui les touchent, et revue de code croisée.

## Actions de formation

### 1. Atelier interne « OWASP Top 10 appliqué à Collector »

- **Public** : les deux développeurs confirmés ; animé par le Lead Dev.
- **Format** : une demi-journée (4 h), sans coût externe.
- **Contenu** : l'OWASP Top 10 sur le code du projet. Cas réel : le bug Notification, de sa découverte
  à son correctif et à ses tests. Puis la règle de revue qui en découle.
- **Quand** : premier sprint qui suit la soutenance.
- **Mesure** : au sprint suivant, chaque endpoint protégé a ses tests 401 (sans jeton) et 403 (jeton
  d'un autre utilisateur), et aucune vulnérabilité High ou Critical n'est ouverte (indicateur 3 de la
  section 9 du README).

### 2. Formation Kubernetes pour développeurs, certification CKAD

- **Public** : les deux développeurs confirmés.
- **Format** : formation en ligne de la Linux Foundation (LFD259, *Kubernetes for Developers*), suivie
  de l'examen CKAD. Budget à valider avec la direction.
- **Quand** : au premier trimestre 2027, à raison d'une demi-journée par semaine.
- **Mesure** : certification CKAD obtenue ; chaque développeur ajuste lui-même les `requests` et
  `limits` d'un service dans le chart Helm, avec relecture du Lead ; aucun `FailedScheduling` en uat ni
  en prod sur le trimestre.
