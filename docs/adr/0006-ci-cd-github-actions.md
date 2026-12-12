# 0006. CI/CD sur GitHub et GitHub Actions

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Le projet a besoin d'un pipeline qui teste, analyse, construit les images et déploie sur trois
environnements, sans opérer un serveur de CI supplémentaire.

## Décision

Le code est hébergé sur **GitHub** et le pipeline tourne sur **GitHub Actions**. Les images sont
publiées sur **GHCR** ; Dependabot et CodeQL complètent la chaîne.

## Conséquences

- Un seul workflow, `.github/workflows/pipeline.yml`, découpé en jobs par type d'étape : tests
  unitaires, d'intégration, frontend, d'acceptation, vulnérabilités, Sonar, puis `build-and-push` et
  les déploiements (section 7).
- Un test ou un scan en échec bloque tout déploiement : `build-and-push` dépend de tous les jobs de
  qualité.
- Les jobs de déploiement tournent sur un runner self-hosted placé à côté du cluster, avec un groupe
  `concurrency` par environnement pour empêcher un déploiement ancien d'écraser un plus récent
  (journal §13, 2026-10-24).
- Le dépôt est public, donc lisible par le jury.
- Les secrets d'infra CI/CD vivent dans les secrets GitHub (voir
  [0019](0019-separation-des-secrets.md)).
