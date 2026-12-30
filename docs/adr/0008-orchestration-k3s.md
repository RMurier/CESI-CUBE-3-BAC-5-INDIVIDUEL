# 0008. Orchestration par K3s sur un serveur déjà provisionné

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Le critère grille #5 demande que l'application tourne dans un environnement managé. À la lecture du
texte exact de la grille, la distinction porte sur l'orchestration (K3s, Helm, CI/CD) face à une
exécution en local sur l'hôte, pas sur l'hébergeur physique (journal §13, 2026-10-16). Un serveur
OVH était déjà provisionné.

## Décision

L'application est orchestrée par **K3s**, distribution Kubernetes légère, sur un serveur déjà
provisionné, et déployée par un chart Helm unique (`infra/helm/collector`).

## Conséquences

- Le critère « environnement managé » est rempli sans service Kubernetes payant.
- K3s fournit Traefik et `metrics-server`, réutilisés pour l'entrée réseau (voir
  [0009](0009-traefik-sans-gateway-applicatif.md)) et l'HPA de Catalog.
- Les trois environnements et le monitoring partagent un même serveur : la RAM limitée guide les
  choix suivants (stack de monitoring minimale, `requests` CPU réduits en dev).
- Les prérequis cluster (Traefik, cert-manager, opérateur Infisical) restent une installation
  manuelle unique, décrite dans `infra/helm/collector/README.md`.
