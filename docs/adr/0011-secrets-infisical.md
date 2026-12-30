# 0011. Secrets gérés par Infisical

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Aucun secret ne doit figurer dans le dépôt ni dans les manifestes K8s. L'utilisateur a demandé
explicitement Infisical.

## Décision

Les secrets applicatifs vivent dans **Infisical** et sont synchronisés vers K8s par l'**Infisical
Secrets Operator** (ressource `InfisicalSecret`, `templates/infisical-secret.yaml`).

## Conséquences

- Pas de secret en clair dans le dépôt, ni `.env` commité.
- Une valeur changée dans Infisical se propage seule vers le Secret K8s (`resyncInterval: 60`), sans
  passer par la CI.
- L'opérateur est un prérequis cluster, installé une fois.
- Chaque nouveau secret (Stripe, SMTP, clé de maintenance, mot de passe Grafana) est une clé de plus
  à renseigner dans le bon scope avant un déploiement (section 12.1, mise en service).
- Le partage entre GitHub et Infisical est précisé par [0019](0019-separation-des-secrets.md).
