# 0024. Déploiements annexes en parallèle de l'application

- Statut : Accepté
- Date : 2026-10-20

## Contexte

L'utilisateur veut que le monitoring et les DAGs Airflow soient « mis à jour à chaque push comme
l'application ». Un seul job de déploiement du monitoring a été jugé trop gros : un échec n'y
désigne pas le chart en cause.

## Décision

Des jobs dédiés déploient les annexes **en parallèle** de `deploy-dev`, `deploy-uat` et
`deploy-prod`, et entre eux : `deploy-prometheus`, `deploy-kube-state-metrics`, `deploy-headlamp`,
`deploy-grafana` (un job par chart) et `deploy-airflow`. Ils ont les mêmes conditions que
l'application : `needs: [build-and-push, scan-images]` (le scan Trivy des images les bloque
aussi), mêmes branches, mêmes environnements GitHub (approbation
« production » pour la prod).

## Conséquences

- Un chart de monitoring ou un DAG modifié est redéployé sans action manuelle ; les pods redémarrent
  seuls quand leur configuration change (annotation `checksum`).
- Un timeout de readiness sur un chart ne bloque pas les autres, et le job en échec désigne le chart
  en cause.
- `deploy-airflow` vise l'instance dev pour `develop` et `master`, l'instance prod pour une release.
- Plus de jobs dans `pipeline.yml`, à garder alignés sur les déclencheurs de l'application.
