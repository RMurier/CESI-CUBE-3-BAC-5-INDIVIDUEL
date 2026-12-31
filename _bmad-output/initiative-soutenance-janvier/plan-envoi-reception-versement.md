---
title: 'Envoi, réception, versement au vendeur et emails'
type: 'feature'
ticket: ''
created: '2026-12-31'
status: 'built'
baseline_revision: 'e0835d5'
route: 'oneshot'
route_source: 'pinned'
risk: 'high'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md', '{project-root}/docs/adr/0021-paiement-stripe-connect.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Le vendeur recevait les frais de port. Rien ne confirme l'envoi ni la réception. L'argent d'une vente de test n'est
pas disponible. Les emails sont du texte brut. Sur Stripe, le partage du montant n'est pas lisible.

**Approach:** Collector garde l'argent ; le vendeur confirme l'envoi, l'acheteur la réception, puis le vendeur reçoit le prix de
l'article moins la commission, sans le port. Détail du partage sur chaque paiement Stripe. Emails HTML avec récapitulatif et bouton.

</frozen-after-approval>

## Implementation Notes

- `Status` reste `Paid` en base ; `ShippedAt`, `ReceivedAt` et `TransferId` portent la suite. L'API renvoie `Shipped` ou `Received`.
- Commandes d'avant : `TransferId = at_payment`, jamais versées une seconde fois.
- Versement pris sur le solde disponible de Collector, sinon rattaché au paiement de l'acheteur (disponible en même temps que lui).
- Commission inchangée : 5 % sur article et port (README section 4).

## Review Triage Log

- Corrigé (élevé) : commande créée par l'ancienne version pendant un déploiement, payée deux fois. Le paiement Stripe fait foi.
- Corrigé (élevé) : vendeur payé après un remboursement ou une contestation. Versement refusé.
- Corrigé (moyen) : textes trop affirmatifs si le versement est différé ; retour à la ligne dans un titre, qui bloquait les emails.
- Corrigé (faible) : onglet fermé pendant la réception, détail des anciennes ventes, liste des ventes indisponible, `var`.
- Accepté : Stripe rejoue une erreur 24 h pour une même clé d'idempotence ; mieux vaut attendre que risquer de payer deux fois.
- Accepté : quelques messages `OrderPaidEvent` sans détail pendant la minute du déploiement.
- Différé : réessayer aussi les versements ratés par Airflow, sans attendre que le vendeur ouvre son portefeuille.

## Verification

- Frontend : suite Jest complète verte (219), puis les suites modifiées ; `tsc` et ESLint sans erreur.
- .NET : build sans avertissement, tests unitaires verts ; intégration en CI. Aperçu de l'email vérifié dans un navigateur.
