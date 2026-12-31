---
title: 'Portefeuille du vendeur avec virement vers son RIB'
type: feature
ticket: ''
created: '2026-12-31'
status: built
baseline_revision: 'a4438de9f0c62979f3a3baef39f97a91741874a6'
route: 'oneshot'
route_source: 'pinned'
risk: 'high'
review: 'quick'
review_source: 'pinned'
lenses_ran: [quick]
review_loop_iteration: 0
context: ['docs/adr/0021-paiement-stripe-connect.md']
---

<frozen-after-approval reason="human-owned intent: do not modify unless human renegotiates">

## Intent

**Problem:** Le vendeur ne voit pas l'argent gagné et ne choisit pas quand le recevoir : Stripe le vire automatiquement.

**Approach:** Comme sur Vinted, une page « Portefeuille » montre l'argent gagné et un bouton le vire vers le RIB.

</frozen-after-approval>

## Implementation Notes

- Virements automatiques désactivés à la création du compte ; comptes existants basculés à la première ouverture du portefeuille.
- Soldes lus chez Stripe, jamais recalculés. Le bouton vire tout le disponible : aucun montant ne vient du navigateur.
- Deux demandes simultanées : la seconde ne trouve plus rien, ou Stripe la refuse faute de solde.
- Le formulaire du RIB passe de « Mon espace » au portefeuille.
- Livré avec `plan-mes-boutiques.md`.

## Review Triage Log

- high, patch : argent d'un ancien compte Express bloqué si le portefeuille coupait ses virements automatiques. Ces comptes ne sont plus modifiés.
- medium, patch : minimum Stripe de 1 € ignoré et refus toujours attribué au RIB, même pour une demande simultanée. Cas distingués.
- medium, patch : solde non relu après un échec. Relu dans tous les cas.
- low, patch : confirmation imprécise, documentation et types. Corrigés.
- medium, limite documentée (ADR 0021) : un vendeur suspendu ne peut plus demander de virement.

## Verification

**Commands:**
- Tests unitaires de Catalog -- expected: succès
- `npx jest`, `npx tsc --noEmit`, `npx eslint src` dans `src/frontend/web` -- expected: succès
- Tests d'intégration -- expected: verts en CI
- Virement réel en mode test sur dev, par l'utilisateur
