# 0030. Conventional Commits en français, avec un scope

- Statut : Accepté
- Date : 2026-12-04

## Contexte

L'historique du dépôt suivait déjà, en pratique, le format Conventional Commits en français. Des
agents de développement (BMAD) interviennent désormais sur le dépôt et doivent suivre la même
règle sans la deviner.

## Décision

Les commits suivent **Conventional Commits, en français, avec un scope** : `fix(airflow): …`,
`feat(catalog): …`. La règle est écrite dans `AGENTS.md`.

## Conséquences

- Historique lisible par service ou par brique, au fil des scopes.
- Les agents appliquent la convention depuis `AGENTS.md`, importé par `CLAUDE.md`.
- Pas d'outil de contrôle automatique (hook ou job CI) : le respect repose sur la relecture.
