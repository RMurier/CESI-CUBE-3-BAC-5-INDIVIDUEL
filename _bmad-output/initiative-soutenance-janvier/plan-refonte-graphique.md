---
title: 'Refonte graphique du site et des emails'
type: 'feature'
ticket: ''
created: '2026-12-31'
status: 'built'
baseline_revision: '90dbabd'
route: 'oneshot'
route_source: 'pinned'
risk: 'medium'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md', '{project-root}/src/frontend/web/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Le site a une apparence générique : blanc, gris, sans identité ni place pour les photos.

**Approach:** Identité inspirée des boîtes de jeux : jaune franc, bleu d'impression, noir, titres larges (police Archivo). Photos
d'objets posées sur un fond clair uni. Toutes les pages et les emails suivent les mêmes règles, en clair, en sombre et sur mobile.

</frozen-after-approval>

## Implementation Notes

- Version sobre demandée après essai sur dev : ni photo sur la connexion et l'accueil, ni aplat jaune, titres normaux, un seul bleu d'accent.
  L'approche ci-dessus (jaune, titres larges) est abandonnée ; les règles communes et la mise en page restent.
- Demande du même jour : dev seulement, uat et prod restent en l'état.

- Couleurs et styles communs (`btn`, `field`, `panel`, `row`, `chip`, `stage`) dans `app/globals.css` ; plus de couleur écrite en dur dans les pages.
- Aucun changement de comportement, sauf : plus de bouton « Acheter » ni « Envoyer un message » sur son propre article.
- Photos de l'accueil : `public/demo/photos`, domaine public ou CC0 (voir `CREDITS.md`).

## Review Triage Log

- Corrigé (moyen) : contour de focus invisible sur le jaune en mode sombre, bord des champs trop pâle (WCAG 1.4.11).
- Corrigé (faible) : focus coupé dans le menu, contraste élevé de Windows, éléments natifs clairs en mode sombre, grand solde sur mobile, type explicite.

## Verification

- `tsc`, ESLint, Jest (232 tests, axe compris) et `next build` verts ; pages regardées dans Edge en clair, en sombre et à 390 px.
