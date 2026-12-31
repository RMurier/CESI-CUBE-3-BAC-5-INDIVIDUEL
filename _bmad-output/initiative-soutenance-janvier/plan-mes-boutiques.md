---
title: 'Mon espace : lister toutes les boutiques du vendeur'
type: bugfix
ticket: ''
created: '2026-12-31'
status: built
baseline_revision: 'a4438de9f0c62979f3a3baef39f97a91741874a6'
route: 'oneshot'
route_source: 'pinned'
risk: 'low'
review: 'quick'
review_source: 'pinned'
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent: do not modify unless human renegotiates">

## Intent

**Problem:** Un vendeur ne voit dans « Mon espace » que les boutiques créées dans le navigateur utilisé. Les vendeurs de démonstration n'en voient aucune.

**Approach:** Catalog expose les boutiques de l'utilisateur connecté, la page les affiche avec leur nombre d'articles.

</frozen-after-approval>

## Implementation Notes

- `GET /shops/mine`, authentifié, déduit le vendeur du jeton. Articles retirés non comptés.
- `known-shops` (mémoire du navigateur) supprimé.
- Les données de démonstration retrouvent aussi une boutique restée vide après une coupure, au lieu de la recréer.

## Review Triage Log

- medium, patch : liste fausse si une boutique est créée pendant ou après un échec de chargement. Liste rechargée depuis le serveur après chaque création.
- low, patch : articles retirés et fonction cliente non testés, type manquant, README incomplet. Complétés.

## Verification

**Commands:**
- `dotnet build src/Collector.sln` et tests unitaires de Catalog -- expected: succès
- `npx jest`, `npx tsc --noEmit`, `npx eslint src` dans `src/frontend/web` -- expected: succès
- Tests d'intégration -- expected: verts en CI (pas de Docker en local)
