---
title: 'Offres de prix, page du vendeur et remise à zéro'
type: 'feature'
ticket: ''
created: '2026-12-31'
status: 'built'
baseline_revision: 'a932a33'
route: 'oneshot'
route_source: 'pinned'
risk: 'high'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md', '{project-root}/src/frontend/web/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Depuis les messages, on ne peut ni acheter ni négocier. On ne sait pas qui est le vendeur. En dev, on ne peut pas repartir de zéro.

**Approach:** Dans la conversation, bouton d'achat et offres de prix que l'autre accepte, refuse ou remplace. Page publique du vendeur avec
ses notes et ses articles en vente. Bouton du back-office qui efface toutes les données, en dev seulement.

</frozen-after-approval>

## Implementation Notes

- Catalog décide du prix ; `OfferChangedEvent` fait écrire l'offre dans le fil par Chat.
- Un paiement commencé avant l'accord est annulé et refait au prix accepté.
- La page du vendeur ne montre jamais ce qu'il a acheté.
- `DataResetRequestedEvent` : consumer enregistré seulement si `DataReset:Enabled`. Les comptes de test créés chez Stripe y restent.
- Données de démonstration : un seul nom par vendeur, articles publiés comme tout le monde (`POST /articles`).

## Review Triage Log

- Corrigé (moyen) : un paiement ouvert avant l'accord faisait encore payer l'ancien prix.
- Corrigé (faible) : commande refaite quand le vendeur monte le prix, paiements ouverts pendant l'effacement, offre affichée périmée,
  panneau perdu lors d'une coupure.
- Accepté : après l'effacement, une session ouverte reste valable 15 minutes (dev seulement).

## Verification

- Compilation, tests unitaires, `tsc`, ESLint, Jest et `next build` verts en local. Tests d'intégration en CI.
