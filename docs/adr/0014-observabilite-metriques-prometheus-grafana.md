# 0014. Métriques avec Prometheus et Grafana

- Statut : Accepté
- Date : 2026-10-11

## Contexte

La soutenance doit montrer la montée en charge (critère #5) avec des courbes : latence, débit, CPU,
nombre de pods. Omnia traite les logs et les alertes, pas les séries de métriques.

## Décision

Les métriques passent par **Prometheus et Grafana**, en complément d'Omnia. Chaque service .NET
expose `/metrics` (prometheus-net) sur un port dédié.

## Conséquences

- Standard Kubernetes : les métriques des pods et de l'HPA s'intègrent sans développement.
- Les dashboards Grafana provisionnés (p95, taux d'erreur, requêtes par seconde, CPU et RAM des
  pods, files RabbitMQ) servent de support visuel aux tests de charge.
- Prometheus et Grafana fournissent l'indicateur « temps de réponse p95 sous charge » de la
  section 9.
- La composition exacte de la stack et ses limites (pas de persistance, pas d'alerting) sont fixées
  par [0023](0023-stack-de-monitoring.md).
