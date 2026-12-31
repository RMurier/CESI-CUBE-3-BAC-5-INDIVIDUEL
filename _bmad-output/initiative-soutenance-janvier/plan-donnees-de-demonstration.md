---
title: 'Données de démonstration : catégories, boutiques, articles et photos'
type: feature
ticket: ''
created: '2026-12-31'
status: built
baseline_revision: '8907e494a839d02670d4d47bcf35628116e8963e'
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

**Problem:** Les environnements sont vides : rien à montrer ni à tester.

**Approach:** Fournir un jeu de données relançable avec un certain nombre de catégories, des boutiques de test, des articles de test et des photos.

</frozen-after-approval>

## Implementation Notes

- Script `infra/seed/seed.py`, sans dépendance, qui passe par les API publiques : modération, évènements et contrôles réels, aucun code de démonstration dans les services.
- Aucun mot de passe dans le dépôt ni en argument : saisie masquée.
- Vendeurs rendus achetables avec les données de test de Stripe ; arrêt avant toute publication si la clé n'est pas `pk_test_`.
- Photos en domaine public ou CC0 uniquement, sources dans `CREDITS.md`.

## Review Triage Log

- medium, patch : clé Stripe réelle, les articles étaient quand même publiés. Arrêt avant toute boutique.
- medium, patch : vendeurs non prêts non signalés. Comptés et annoncés à la fin.
- medium, patch : mot de passe refusé peu clair, saisie unique. Message précis et double saisie.
- medium, patch : coupures réseau et panne de Stripe mal gérées. Message clair, la panne de Stripe n'arrête plus tout.
- low, patch : contrôle HTTPS contournable. Nom d'hôte comparé exactement.
- low, patch : photo d'un autre modèle d'Atari. Retirée.
- low, patch : au-delà de 500 articles, doublons possibles. Arrêt.
- low, rejet : boutique vide en double si coupure juste après sa création. Très rare et sans effet visible.
- low, rejet : catégories « Figurines » et « Baskets » vides. Voulu, pour publier en direct pendant la démonstration.
- low, rejet : tests absents de la CI. Outil ponctuel, testé à la main.

## Verification

**Commands:**
- `python3 -m unittest discover -s infra/seed` -- expected: succès
- Exécution sur dev par l'utilisateur (mot de passe administrateur requis)
