# 0016. Stratégie de branches : develop, uat, master

- Statut : Remplacé par [0017](0017-strategie-de-branches-revisee.md)
- Date : 2026-10-14

## Contexte

Le pipeline CD visait une branche `main` et un schéma de déploiement par tags, alors que le dépôt
utilise `master` comme branche par défaut : le déclencheur `main` ne s'était jamais déclenché
(journal §13, 2026-10-14). Il fallait aligner le CD sur les branches réelles, simplement, pour un
développeur seul.

## Décision

Une branche par environnement, déployée à chaque push : **`develop` → dev, `uat` → uat,
`master` → prod**, sans tags. Le déploiement prod est protégé par l'environnement GitHub
« production » (reviewer requis). Les images sont toujours taguées `sha-<courte>`.

## Conséquences

- Le CD suit enfin les branches réelles du dépôt.
- Le schéma par tags est abandonné.
- Trois branches à garder synchronisées : en pratique leur contenu ne divergeait jamais, et chaque
  promotion demandait un fast-forward manuel. C'est ce coût qui a conduit à
  [0017](0017-strategie-de-branches-revisee.md).
