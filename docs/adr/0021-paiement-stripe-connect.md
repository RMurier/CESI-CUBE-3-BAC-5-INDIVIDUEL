# 0021. Paiement sur le site avec Stripe Connect

- Statut : Accepté
- Date : 2026-10-20, révisé le 2026-12-31

## Contexte

Collector se rémunère par une commission de 5 % sur chaque vente. L'utilisateur exige qu'elle soit
réellement prélevée, même en démo. Le POC ne doit stocker aucune donnée de carte ni bancaire, pour
garder un périmètre PCI minimal.

La première version (2026-10-20) envoyait l'acheteur sur la page Stripe Checkout et le vendeur sur le
parcours d'inscription Stripe Connect Express. Révision du 2026-12-31, à la demande de l'utilisateur :
**personne ne quitte le site**, et le vendeur n'a aucun accès à Stripe.

## Décision

- **Acheteur** : les champs carte (Stripe Elements, au style du site) sont affichés dans la page de la
  commande. Carte uniquement : pas de moyen de paiement qui redirige.
- **Vendeur** : identité et RIB sont saisis dans « Portefeuille ». Le navigateur les envoie directement à
  Stripe et reçoit des **jetons**, seuls transmis à Catalog. Ces jetons sont de toute façon obligatoires
  pour une plateforme française (DSP2).
- **Compte vendeur sans tableau de bord Stripe** : c'est Collector qui recueille les informations
  demandées, y compris une pièce d'identité ou un justificatif de domicile si besoin.
- **Circuit de l'argent** : Collector encaisse tout et garde l'argent. Le vendeur confirme l'envoi, l'acheteur
  confirme la réception, et c'est seulement là que Collector verse au vendeur le **prix de l'article moins la
  commission** (*separate charges and transfers*). La commission est de 5 % du prix de l'article, sans le port depuis le 2026-12-31
  (`Order.CommissionAmount`, figée sur la commande). Les **frais de port restent à Collector**, qui paie le
  transport. Une clé d'idempotence et une recherche préalable empêchent de payer deux fois ; un versement
  raté est réessayé à l'ouverture du portefeuille.
- **Détail dans Stripe** : chaque paiement porte en métadonnées le total, les frais de port, la commission et la
  part du vendeur, puis, une fois le vendeur payé, les frais Stripe et ce qui reste vraiment à Collector.
- **Portefeuille** : les virements automatiques sont désactivés. L'argent des ventes reste sur le compte du
  vendeur jusqu'à ce qu'il demande un virement de tout le solde disponible. Les soldes affichés viennent de
  Stripe, Collector ne les recalcule pas.
- **Pas de double vente** : la commande est enregistrée avant l'appel à Stripe, et un index unique
  n'autorise qu'une commande en attente ou payée par article.
- Un vendeur dont le compte n'est pas prêt ne peut pas vendre (`POST /orders` répond 409).
- Le code passe par `IPaymentGateway`, testable sans réseau.

- Un ancien compte Express, inutilisable sur le site, est oublié automatiquement : le vendeur ressaisit ses
  informations une fois.

## Options écartées

- **Pages Stripe (Checkout, inscription Express)** : moins de code, mais on quitte le site.
- **Composants Stripe Connect intégrés** : restent des écrans Stripe et peuvent ouvrir une fenêtre.
- **Saisir la carte dans nos propres champs** : le numéro passerait par notre page et ferait entrer
  Collector dans le périmètre PCI complet.

## Conséquences

- Aucune donnée de carte ni bancaire chez Collector.
- Clé publiable `Stripe__PublishableKey` ajoutée à la configuration de Catalog, qui la donne au navigateur.
- La politique de sécurité du site (CSP) autorise les domaines Stripe nécessaires, et eux seuls.
- La validation 3D Secure s'affiche dans la page : c'est l'écran de la banque, imposé par la loi.
- Le vendeur doit accepter les conditions du prestataire (lien dans le formulaire), obligation légale.
- Collector porte les frais Stripe et les soldes négatifs éventuels des vendeurs, et doit suivre
  l'évolution des informations exigées.
- Le webhook `/webhooks/stripe` vérifie la signature HMAC et traite de façon idempotente ; chaque
  environnement a son endpoint et son `Stripe__WebhookSecret` dans Infisical.
- Stripe impose de virer les fonds sous 90 jours. La page le rappelle au vendeur, mais aucun virement forcé
  n'est fait : limite assumée.
- Un vendeur suspendu ne peut plus se connecter, donc plus demander de virement : son argent attend sa
  réactivation, ou un virement lancé par Collector depuis le tableau de bord Stripe.
- Si l'acheteur ne confirme jamais la réception, l'argent reste chez Collector : pas de confirmation automatique
  après un délai, faute de suivi du transporteur. Limite assumée.
- Le compte Stripe de Collector doit être en virements manuels : l'argent des ventes en cours doit y rester pour
  pouvoir payer les vendeurs.
- Les commandes payées avant cette règle ont été versées au vendeur dès le paiement, port compris.
- Limites assumées : vendeurs particuliers en France, pas de
  remboursement ni de litige automatisés, pas d'outbox pour `OrderPaidEvent` (section 12.1).
