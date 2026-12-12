# 0017. Stratégie de branches révisée : develop, master, release

- Statut : Accepté
- Remplace [0016](0016-strategie-de-branches.md)
- Date : 2026-10-20

## Contexte

Avec [0016](0016-strategie-de-branches.md), `develop`, `uat` et `master` ne divergeaient jamais
vraiment en contenu : les garder synchronisées demandait un fast-forward manuel à chaque
promotion, observé en session. Un troisième push pour aller en prod est aussi un geste peu explicite.

## Décision

**`develop` → dev, `master` → uat, release taguée publiée depuis `master` → prod**. La branche
`uat` dédiée est abandonnée. Le job `deploy-prod` ne reconstruit pas d'image : il réutilise, par son
SHA, l'image déjà construite et poussée lors du push sur `master` qui a précédé la release.
L'approbation de l'environnement GitHub « production » reste requise.

## Conséquences

- Deux branches longues au lieu de trois ; le travail se fait sur `develop`.
- Ce qui tourne en prod est exactement ce qui a été validé en uat.
- La mise en prod est un geste versionné et explicite (une release), plus sûr qu'un simple push.
- Les jobs annexes (monitoring, Airflow) suivent les mêmes déclencheurs (voir
  [0024](0024-deploiements-annexes.md)).
