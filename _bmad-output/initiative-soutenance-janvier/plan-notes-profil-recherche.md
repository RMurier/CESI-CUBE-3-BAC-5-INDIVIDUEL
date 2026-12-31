---
title: 'Notes, mot de passe oublié, profil, recherche et commission'
type: 'feature'
ticket: ''
created: '2026-12-31'
status: 'built'
baseline_revision: 'a75a093'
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

**Problem:** On ne peut ni noter l'autre personne d'une vente (exigence du sujet), ni retrouver son compte sans mot de passe, ni chercher
un article. La commission porte aussi sur le port.

**Approach:** Notes de 1 à 5 après réception ; lien de 15 min par email, date limite en base, purge quotidienne par Airflow ; nom et mot de
passe modifiables ; recherche par mots, prix et catégorie ; numéro de suivi fictif ; commission sur l'article seul ; mentions légales
avec le contact choisi par l'utilisateur. Pas de bouton de réclamation, absent du sujet. Dev seulement.

</frozen-after-approval>

## Implementation Notes

- La commission est figée à la commande : les anciennes commandes gardent la leur.
- Notes sans texte libre : rien à modérer, aucune coordonnée échangée.
- Hébergeur : adresse relevée dans les conditions de Hostinger.

## Review Triage Log

- Corrigé (élevé) : après un changement de mot de passe, un ancien appareil pouvait fermer la nouvelle session.
- Corrigé (moyen) : changement de nom perdu et compte révélé si RabbitMQ est en panne, lien en attente encore valable après un changement.
- Corrigé (faible) : filtres ignorés par d'anciens navigateurs, prix hors limite, note donnée à un compte supprimé, texte des mentions légales.
- Accepté : un renouvellement de session simultané, à quelques millisecondes près, peut survivre au changement.

## Verification

- Compilation, tests unitaires, `tsc`, ESLint, Jest et `next build` verts en local ; pages regardées dans Edge. Tests d'intégration en CI.
