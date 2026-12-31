---
title: 'Paiements entièrement sur le site'
type: feature
ticket: ''
created: '2026-12-31'
status: built
baseline_revision: '18148c20d2fd46eafc00b6517fe8e858d51211c8'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Le vendeur et l'acheteur sont envoyés sur des pages Stripe, et deux acheteurs simultanés peuvent payer le même article unique. L'utilisateur exige que tout se fasse sur le site (« je veux que tout soit fait SUR LE SITE », 2026-12-31).

**Approach:** Écran Collector pour l'identité et le RIB du vendeur, transmis à Stripe par jetons depuis le navigateur ; champs carte dans la page de commande ; réservation de l'article en base avant tout appel à Stripe. L'argent est encaissé par Collector, 5 % sont retenus, le reste est reversé.

**Success signal:** sur dev, un vendeur saisit son RIB puis un acheteur paie avec une carte de test sans jamais quitter le domaine du site, et la commande passe à « Payée ».

**Demande ajoutée par l'utilisateur (2026-12-31) :** le tableau de bord Stripe de Collector montre pour chaque vente le total payé, la commission et le montant reversé ; le vendeur n'y a aucun accès.

## Boundaries & Constraints

**Always:** Identité, IBAN et carte ne passent jamais par les serveurs Collector (jetons créés par Stripe.js avec la clé publiable). Seule la carte est acceptée. La clé publiable vient de la configuration (`Stripe__PublishableKey`), jamais du code. Un seul ordre actif (Pending ou Paid) par article, garanti par la base. Le webhook reste la seule source de vérité du paiement. Types explicites, aucun tiret long, SQL idempotent.

**Never:** Redirection ou fenêtre d'inscription Stripe ; stockage de l'IBAN ; remboursement automatique ; nouveaux évènements webhook à configurer ; vendeurs professionnels (particuliers en France uniquement).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| V1 | Première configuration | jetons compte + RIB | compte connecté créé, état relu | refus Stripe : message clair, rien d'enregistré |
| V2 | Pièce demandée | Stripe exige un document | champ d'envoi affiché sur le site | |
| V3 | Changement de RIB | compte prêt, jeton RIB seul | RIB remplacé | |
| A1 | Achat | article publié | commande réservée puis page de commande avec champs carte | échec Stripe : réservation annulée, article libre |
| A2 | Deux acheteurs simultanés | même article | un seul 201, l'autre 409 | |
| A3 | Même acheteur revient | commande Pending récente | même commande renvoyée | |
| A4 | Réservation de plus de 30 min | Pending périmée | session fermée, commande annulée, nouvel achat possible | session déjà payée : 409 |
| A5 | Paiement reçu sur commande annulée | webhook Completed | alerte journalisée, remboursement manuel | |
| S1 | Suivi côté Collector | vente payée | total, commission, reversement, article et numéro de commande lisibles dans Stripe | |
| C1 | Clé absente | pas de clé secrète ou publiable | 503, message « indisponible » | |

</frozen-after-approval>

## Code Map

- `src/services/Catalog/Catalog.Api/Payments/{IPaymentGateway,StripePaymentGateway,PendingOrderCanceller}.cs` -- frontière Stripe ; seam de test interne à adapter
- `src/services/Catalog/Catalog.Api/Endpoints/{PayoutEndpoints,OrderEndpoints,MaintenanceEndpoints}.cs`
- `src/services/Catalog/Catalog.Api/Infrastructure/{CatalogDbContext,CatalogSchemaUpgrades}.cs` -- index filtré, modèle et rattrapage SQL
- `src/services/Catalog/Catalog.Api.Tests/{FakePaymentGateway,OrderEndpointsTests,PayoutAndMaintenanceTests,StripePaymentGatewayTests}.cs`
- `src/frontend/web/src/{components/PayoutSetup.tsx,components/BuyButton.tsx,lib/api/orders.ts,app/commandes/[id]/OrderDetailClient.tsx}`, `src/frontend/web/next.config.ts` (CSP)
- `infra/helm/collector/{values.yaml,README.md}`, `docs/adr/0021-paiement-stripe-connect.md`, `README.md` (sections 4, 7, 10.1, 12)
- Ne pas toucher : `ParseWebhook` et les 3 évènements `checkout.session.*`, `ArticlePhoto*`.

## Tasks & Acceptance

**Execution:**
- [x] `Payments/` -- session Checkout `ui_mode=elements`, carte seule ; compte sans tableau de bord créé ou mis à jour par jetons ; état du compte -- cœur du changement
- [x] `Infrastructure/` -- index unique filtré `ArticleId` où `Status <> 'Cancelled'`, modèle et SQL idempotent tolérant aux doublons -- double vente
- [x] `Endpoints/` -- `PUT` et `GET /seller/payout-account`, `POST /orders` (réserve d'abord), `GET /orders/{id}/payment`, péremption qui ferme la session
- [x] `Catalog.Api.Tests/` -- couvrir la matrice, dont deux achats simultanés
- [x] `src/frontend/web/` -- écran vendeur, champs carte, CSP, tests et accessibilité
- [x] `infra/`, `docs/`, `README.md` -- clé publiable, ADR 0021 révisé, décision section 4

**Acceptance Criteria:**
- WHEN un vendeur ou un acheteur termine son parcours, the system shall n'avoir jamais changé de domaine.
- WHEN un vendeur envoie ses informations, the system shall ne transmettre à Catalog que des identifiants de jetons.

## Implementation Notes

- 2026-12-31 : point de contrôle 1 considéré comme validé par la consigne explicite et répétée de l'utilisateur.
- Implémenté directement dans la session. Le SDK .NET ne propose plus `PaymentMethodTypes` : `AllowedPaymentMethodTypes = ["card"]`. `CanReceiveFunds` séparé de l'état affiché, pour ne pas bloquer les ventes quand une pièce est demandée à un compte encore actif.
- `CloseCheckoutSessionAsync` distingue une session expirée d'une session réglée : une commande réglée n'est jamais annulée.

## Plan Change Log

## Review Triage Log

Passe 1 (quick) : 1 high, 9 medium, 4 low, 0 false. Tous vérifiés dans le code.

| Constat | Verdict | Suite | Preuve ou action |
|---|---|---|---|
| Panne réseau à la fermeture d'une session | medium | patch | passe par `CallAsync` |
| Délai dépassé non géré | medium | patch | distingué d'une annulation par l'appelant |
| Actualisation ratée : formulaire carte détruit | high | patch | l'erreur n'efface plus une commande affichée |
| Faux « confirmation en cours » | medium | patch | réglé, expiré et vendeur distingués |
| Panne présentée comme un refus | medium | patch | 422 si refus, 502 si panne |
| RIB refusé affiché « prêt » | medium | patch | toute demande prime sur « prêt » |
| Justificatif de domicile sans écran | medium | patch | champ dédié, recto et verso pour l'identité |
| Anciens comptes Express | medium | patch | compte trouvé dans le bac à sable : ligne oubliée, le vendeur recommence |
| Clé publiable absente : webhooks coupés | medium | patch | seule la clé secrète désactive la passerelle |
| Matrice non couverte (C1, A4 en maintenance) | medium | patch | tests ajoutés |
| Index absent si deux ventes déjà payées | low | rejet partiel | aucun paiement n'a abouti avant cette version ; lecture tolérante aux doublons |
| Doublons annulés sans fermer la session | low | rejet | fenêtre de 30 min au seul déploiement, alerte A5 |
| README : évènements webhook en trop | low | patch | liste ramenée à deux |
| Types explicites, script vidéo périmé | low | patch | corrigés |

## Design Notes

- Session Checkout en mode `elements` plutôt que PaymentIntent : garde l'expiration à 30 min et les webhooks déjà configurés.
- Comptes par `controller` (API v1) : `requirement_collection=application`, `stripe_dashboard=none`, frais et pertes à la plateforme. Les jetons de compte sont obligatoires pour une plateforme française.
- `@stripe/stripe-js` seul, sans la bibliothèque React : il sert à la fois aux jetons et aux champs carte.
- 3D Secure s'affiche dans la page : c'est l'écran de la banque, imposé par la loi.

## Verification

**Commands:**
- `dotnet test src/Collector.sln --filter "Category=Unit"` -- expected: vert, 0 avertissement
- `npx tsc --noEmit && npx eslint . && npx jest && npm run build` dans `src/frontend/web` -- expected: vert
- CI sur `develop` (intégration, acceptation, Sonar, Trivy) -- expected: vert

**Manual checks (if no CLI):**
- Sur dev : parcours vendeur puis acheteur avec données et carte de test.
