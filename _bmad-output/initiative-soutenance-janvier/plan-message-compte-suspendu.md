---
title: 'Compte suspendu : message clair et déconnexion'
type: bugfix
ticket: ''
created: '2026-12-31'
status: built
baseline_revision: '88b0959b12df626596c2acea0f596e419cfe8393'
route: 'oneshot'
route_source: 'pinned'
risk: 'medium'
review: 'quick'
review_source: 'pinned'
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent: do not modify unless human renegotiates">

## Intent

**Problem:** Un compte suspendu qui se connecte voit « Connexion impossible. », sans explication. S'il était déjà connecté, il le reste.

**Approach:** Afficher « Votre compte est suspendu. Pour toute réclamation, merci de contacter contact@romainmurier.com. » et déconnecter la personne si sa session était ouverte.

</frozen-after-approval>

## Implementation Notes

- Code écrit avant ce plan, puis remis dans le workflow : la demande est arrivée pendant un autre travail.
- Le message vient d'Identity (`SuspendedAccount`), en 403, à la connexion (après vérification du mot de passe) et sur le nouveau `POST /auth/session` et sur `/auth/refresh`.
- Le site interroge `/auth/session` à l'ouverture, toutes les 30 s et au retour sur l'onglet ; seul un 403 déconnecte, jamais une panne.
- Limite : le jeton reste accepté par les API jusqu'à 15 min, pour qui les appelle hors du site.

## Review Triage Log

- medium, patch : jeton d'accès expiré, personne jamais déconnectée. La vérification utilise maintenant le jeton de rafraîchissement, même révoqué.
- medium, patch : `/auth/refresh` répondait 401 sans message. Il répond 403 avec le message.
- low, patch : délai documenté faux dans ce cas ; il est juste depuis les deux corrections.
- medium, patch : minuterie et retour sur l'onglet non testés. Tests ajoutés.
- low, patch : types explicites manquants dans les tests. Ajoutés.

## Verification

**Commands:**
- `dotnet build src/Collector.sln` -- expected: 0 erreur, 0 avertissement
- `npx jest`, `npx tsc --noEmit`, `npx eslint` dans `src/frontend/web` -- expected: succès
- Tests d'intégration Identity -- expected: verts en CI (pas de Docker en local)
