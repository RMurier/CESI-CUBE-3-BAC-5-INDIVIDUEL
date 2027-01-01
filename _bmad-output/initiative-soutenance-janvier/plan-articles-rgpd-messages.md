---
title: 'Articles sans boutique, RGPD et livraison dans les messages'
type: 'feature'
ticket: ''
created: '2026-12-31'
status: 'built'
baseline_revision: '8cb5e89'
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

**Problem:** Créer une boutique avant de vendre est inutile, le site ne donne aucun droit RGPD, et les messages ne disent pas où en
est la livraison.

**Approach:** Publier directement un article ; copier ses données et supprimer son compte, avec une page de confidentialité ; suivre
la livraison dans la conversation, comme sur Vinted. Retirer du pied de page « Projet d'études : aucun paiement réel. ».

</frozen-after-approval>

## Implementation Notes

- `Shop` devient un rangement interne : rien n'est détruit (ADR 0033).
- Suppression du compte en deux temps : vérification synchrone auprès de Catalog, puis `UserDeletedEvent` (ADR 0034).
- Chat consomme `OrderPaid`, `OrderShipped`, `OrderReceived` ; étape monotone, écrite une seule fois. `ArticleId` et l'autre personne
  ajoutés aux deux derniers événements ; un événement sans article est ignoré.
- Devenir vendeur renouvelle le jeton tout de suite : le portefeuille refusait l'accès jusqu'à 15 min.
- Dev seulement, à la demande de l'utilisateur.

## Review Triage Log

- Corrigé (élevé) : un vendeur pouvait supprimer son compte pendant le paiement d'un acheteur.
- Corrigé (moyen) : jeton encore valable d'un compte supprimé (vente ou achat), articles vendus non effacés, étape de livraison perdue si
  Catalog est indisponible, compte Stripe non fermé sans avertissement.
- Corrigé (faible) : textes de la page de confidentialité, confirmation après suppression, commande non rechargée dans la conversation.
- Reporté : publication d'événement et validation non atomiques, purge des commandes après 10 ans.

## Verification

- Compilation, tests unitaires, `tsc`, ESLint, Jest et `next build` verts en local ; pages regardées dans Edge. Tests d'intégration en CI.
