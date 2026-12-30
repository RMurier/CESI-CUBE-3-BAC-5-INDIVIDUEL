# 0021. Paiement par Stripe Checkout et Stripe Connect Express

- Statut : Accepté
- Date : 2026-10-20

## Contexte

Collector se rémunère par une commission de 5 % sur chaque vente. L'utilisateur exige qu'elle soit
réellement prélevée, même en démo. Le POC ne doit stocker aucune donnée de carte ni bancaire, pour
garder un périmètre PCI minimal. Le premier flux, en Stripe Checkout simple (2026-10-19), a été
remplacé par Stripe Connect pour prélever réellement la commission (journal §13, 2026-10-20).

## Décision

- **Stripe Checkout hébergé**, en mode test, plutôt qu'Elements.
- **Stripe Connect Express** en *destination charge* avec `application_fee_amount` : la commission
  de 5 %, calculée sur article et port, est figée et persistée sur la commande
  (`Order.CommissionAmount`) puis retenue par la plateforme ; le net part sur le compte Connect du
  vendeur.
- Un vendeur sans compte Connect actif ne peut pas vendre (`POST /orders` répond 409).
- Le code passe par `IPaymentGateway`, testable sans réseau.

## Conséquences

- Aucune donnée de carte ni bancaire chez Collector.
- La commission est réellement prélevée en démo.
- Le webhook `/webhooks/stripe` vérifie la signature HMAC et traite de façon idempotente.
- Chaque environnement a son endpoint webhook et son `Stripe__WebhookSecret` dans Infisical.
- Limites assumées : pas de remboursement ni de litige, pas d'outbox pour `OrderPaidEvent`
  (section 12.1).
