# 0023. Stack de monitoring minimale dans un namespace partagé

- Statut : Accepté
- Date : 2026-10-20

## Contexte

Prometheus et Grafana sont retenus pour les métriques (voir
[0014](0014-observabilite-metriques-prometheus-grafana.md)), mais tout tourne sur un serveur unique
à la RAM limitée. Pour la démo de scalabilité, il faut voir les pods se créer pendant un test de
charge.

## Décision

- **Prometheus, kube-state-metrics, Grafana et Headlamp**, un chart par dossier (`infra/prometheus`,
  `infra/kube-state-metrics`, `infra/grafana`, `infra/headlamp`).
- Un seul namespace `collector-monitoring` pour les trois environnements.
- Pas d'ArgoCD (le pipeline fait déjà `helm upgrade`), pas de Loki (les logs vont dans Omnia), pas
  d'Alertmanager.
- Mot de passe admin Grafana dans Infisical (`/monitoring`) ; Headlamp en lecture seule (jeton
  `view`).

## Conséquences

- Empreinte mémoire réduite : quelques centaines de Mo pour Prometheus et Grafana.
- Le dashboard « Scalabilité » montre charge k6, CPU rapporté au seuil HPA, réplicas demandés et
  prêts, pods par état ; Headlamp montre pods, HPA et événements en direct.
- Prometheus n'a pas de persistance (`emptyDir`, rétention 2 jours) ni d'alerting : choix assumé
  (section 12.1).
- Déployé à chaque push comme l'application (voir [0024](0024-deploiements-annexes.md)).
