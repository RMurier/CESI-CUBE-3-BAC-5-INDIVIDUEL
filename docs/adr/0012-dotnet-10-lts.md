# 0012. .NET 10 (LTS)

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Le projet démarre en octobre 2026 et doit choisir une version de .NET pour tous ses services.

## Décision

Tous les services ciblent **.NET 10**, la dernière version LTS à la date du projet. Le SDK est épinglé
par `global.json` et le framework cible fixé une seule fois dans `src/Directory.Build.props`.

## Conséquences

- Une seule version de runtime pour les cinq services et leurs tests.
- Les Dockerfiles copient `global.json` et `src/Directory.Build.props`, d'où un build d'image depuis
  la racine du dépôt.
- Les montées majeures proposées par Dependabot (.NET 11) sont écartées ; seules les montées patch
  et mineures sont retenues (journal §13, 2026-12-04).
- Les dépendances transitives vulnérables sont épinglées dans `src/Directory.Build.props`.
