# 0019. Séparation des secrets entre GitHub et Infisical

- Statut : Accepté
- Date : 2026-10-15

## Contexte

`KUBE_CONFIG_B64` était dupliqué trois fois dans Infisical (dev, uat, prod) alors que les trois
environnements tournent sur le même cluster physique. Des secrets d'environnement GitHub ont d'abord
été retenus, puis écartés le même jour : `deploy-prod` est déjà bloqué par l'approbation de
l'environnement « production », dupliquer la valeur n'ajoutait aucune barrière (journal §13,
2026-10-15). Changer de serveur ne devait demander aucune étape manuelle côté Infisical.

## Décision

- **Secrets de dépôt GitHub**, une valeur de chaque : secrets d'infra CI/CD uniquement
  (`KUBE_CONFIG_B64`, `INFISICAL_CLIENT_ID` / `INFISICAL_CLIENT_SECRET`, `SONAR_HOST_URL` /
  `SONAR_TOKEN`).
- **Infisical** : secrets applicatifs uniquement, jamais lus par la CI, synchronisés en continu vers
  K8s par l'opérateur (`resyncInterval: 60`).
- Le Secret d'authentification de l'opérateur (`infisical-machine-identity`) est reprovisionné par
  le chart à chaque déploiement, via `--set-string` depuis les secrets GitHub ci-dessus.

## Conséquences

- La CI ne voit jamais un secret applicatif.
- Changer de serveur revient à mettre à jour `KUBE_CONFIG_B64` : le push suivant reprovisionne
  `infisical-machine-identity` dans les trois namespaces, sans `kubectl create secret` manuel.
- Une valeur Infisical modifiée se propage en environ 60 s, sans passer par la CI.
- Restent manuels les prérequis cluster : Traefik, cert-manager et l'opérateur Infisical.
