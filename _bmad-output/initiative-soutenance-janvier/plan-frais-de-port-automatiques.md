---
title: 'Frais de port automatiques selon la taille du colis'
type: feature
ticket: ''
created: '2026-12-31'
status: built
baseline_revision: '4d69184d6466f86c69764b7ca66dbe6415e96f4d'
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

**Problem:** Le vendeur saisit lui-même les frais de port de son article.

**Approach:** Les frais de port sont calculés automatiquement en fonction de la taille du colis ; le vendeur ne choisit que la taille.

</frozen-after-approval>

## Implementation Notes

- Quatre tailles dans `ParcelSize` (Catalog), servies par `GET /parcel-sizes` : le site affiche le tarif, le serveur seul le fixe.
- `POST /shops/{id}/articles` reçoit `parcelSize` à la place de `shippingCost` ; taille absente ou inconnue : 400.
- L'article garde le montant figé à sa création, donc pas de colonne en plus et les articles existants ne changent pas.
- Ajout demandé après livraison : chaque taille a des dimensions maximales en plus du poids.
- Tarifs choisis par défaut, à confirmer par l'utilisateur ; ce ne sont pas ceux d'un transporteur.

## Review Triage Log

- medium, patch : tarifs non chargés, publication bloquée sans explication. Message affiché.
- medium, patch : test ne prouvant pas qu'un `ShippingCost` envoyé est ignoré. Cas ajouté.
- low, patch : aide de test renvoyant un article périmé. Corrigé.
- low, patch : `GET /parcel-sizes` absent du README. Ajouté.
- low, patch : tarifs présentés comme définitifs. Précisé dans le code, confirmation demandée à l'utilisateur.
- low, patch : texte d'aide dans le nom accessible du champ. Relié par `aria-describedby`.

## Verification

**Commands:**
- `dotnet build src/Collector.sln` et tests `Category=Unit` de Catalog -- expected: succès
- `npx jest`, `npx tsc --noEmit`, `npx eslint` dans `src/frontend/web` -- expected: succès
- Tests d'intégration et d'acceptation -- expected: verts en CI (pas de Docker en local)
