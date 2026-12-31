---
title: 'Données de démonstration depuis le back-office (dev et uat)'
type: feature
ticket: ''
created: '2026-12-31'
status: built
baseline_revision: '67264c1372a20f53a1e179df386623fd36a4187d'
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

**Problem:** Les données de démonstration ne se créent que par un script en ligne de commande.

**Approach:** Un compte admin peut les créer depuis le back-office du site, en dev et en uat seulement.

</frozen-after-approval>

## Implementation Notes

- Remplace le script `infra/seed` (jamais utilisé), supprimé pour ne pas maintenir deux versions. Catalogue et photos déplacés dans `src/frontend/web/public/demo`.
- `createDemoData` tourne dans le navigateur de l'admin et n'utilise que les API existantes : aucun endpoint ajouté, donc aucun pouvoir nouveau si quelqu'un appelle le code hors de l'onglet.
- Onglet affiché si `DEMO_DATA_ENABLED=true` (`global.demoData` du chart, `false` par défaut), lu à l'exécution : pas de branchement sur l'environnement dans le code.
- Arrêt avant toute boutique si la clé Stripe n'est pas une clé de test.

## Review Triage Log

- high, patch : changer d'onglet permettait une deuxième création en parallèle (doublons). Panneau gardé monté, une seule création à la fois.
- high, patch : débit limité pendant le renouvellement du jeton, l'admin était déconnecté. Session gardée sur 429.
- medium, patch : catégorie existante avec une autre casse bloquante. Comparaison sans la casse.
- medium, patch : mot de passe de l'acheteur non vérifié, compte suspendu mal expliqué, attente sans limite, conseils de relance trompeurs.
- medium, patch : panneau et limitation de débit non testés. Tests ajoutés.
- low, patch : boutique vide en double après une coupure. Photos chargées avant la création de la boutique ; le cas restant est très rare.
- low, rejet : clé Stripe non vérifiée si Stripe ne répond pas. L'onglet n'existe pas en prod, et rien n'est envoyé à Stripe dans ce cas.

## Verification

**Commands:**
- `npx jest`, `npx tsc --noEmit`, `npx eslint` dans `src/frontend/web` -- expected: succès (`next build` : fait par la CI)
- `helm template` pour dev, uat et prod -- expected: `DEMO_DATA_ENABLED` à true, true, false
- Création sur dev par l'utilisateur
