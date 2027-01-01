---
title: 'Site en français et en anglais'
type: 'feature'
ticket: ''
created: '2027-01-01'
status: 'built'
baseline_revision: '2d216a0'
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

**Problem:** Le contexte de Collector prévoit l'international, le site n'existe qu'en français.

**Approach:** Tout le site en français et en anglais, back-office compris, avec un bouton pour changer. La publicité ciblée est
reportée au PMV2.

</frozen-after-approval>

## Implementation Notes

- Le texte français sert de clé, voir l'ADR 0036. Sans dépendance ni adresse en `/en`.
- Emails et textes des vendeurs restent en français.

## Review Triage Log

- Corrigé (moyen) : messages de service sans traduction ; un message tapé par quelqu'un pouvait être traduit dans la liste ;
  « Nom » traduit par « Name » au lieu de « Last name » dans le formulaire envoyé à Stripe.
- Corrigé (faible) : noms « Compte supprimé », montants dans les notifications, langue des champs carte, conditions de paiement,
  messages automatiques au back-office, portée du test dans les documents.
- Limite gardée : avancement de la création des données de démonstration en français.

## Verification

- `tsc`, ESLint, Jest et `next build` verts en local. Écrans relus en anglais, et barre du haut à 360 et 390 px.
