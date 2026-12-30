# 0010. Trois environnements : dev, uat, prod

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Le POC doit montrer un cycle de livraison réaliste avec promotion entre environnements, sans
maintenir des manifestes différents pour chacun.

## Décision

**Trois environnements, dev, uat et prod**, chacun dans un namespace K8s dédié (`collector-dev`,
`collector-uat`, `collector-prod`). Un seul chart Helm, avec un fichier de valeurs par environnement
(`values-dev.yaml`, `values-uat.yaml`, `values-prod.yaml`).

## Conséquences

- Un environnement se déploie sans changer de template.
- Ce qui varie entre environnements vient de variables d'environnement (ConfigMap et Secret du
  chart) : aucun branchement sur l'environnement dans le code.
- Les écarts volontaires restent visibles dans les fichiers de valeurs, par exemple les `requests`
  CPU réduits en dev pour la démo d'HPA.
- Chaque environnement a son domaine (voir [0018](0018-nom-de-domaine.md)) et son scope Infisical ;
  le scope de l'uat s'appelle `staging`.
- Le lien entre branches et environnements est fixé par
  [0017](0017-strategie-de-branches-revisee.md).
