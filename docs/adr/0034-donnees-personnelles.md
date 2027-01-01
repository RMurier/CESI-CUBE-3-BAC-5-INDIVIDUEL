# 0034. Données personnelles : copie et suppression

- Statut : Accepté
- Date : 2026-12-31

## Contexte

Le RGPD donne à chacun le droit d'obtenir ses données et de les faire effacer. Elles sont réparties entre quatre services,
dont aucun ne lit la base d'un autre.

## Décision

- **Copie** : chaque service répond à `GET /me/data` pour la personne connectée ; le site assemble un fichier JSON.
- **Suppression** : `POST /me/delete` sur Identity, avec le mot de passe. Identity demande d'abord à Catalog
  (`GET /me/deletion-blockers`) si une commande ou de l'argent est en attente. Si oui, ou si Catalog ne répond pas, le compte reste.
- Identity efface le compte et ses sessions puis publie `UserDeletedEvent` :
  - Catalog efface descriptions et photos, retire les articles non vendus, efface le nom du vendeur et ferme son compte Stripe ;
  - Chat efface le nom et le texte des messages, l'autre personne garde les siens ;
  - Notification efface centres d'intérêt et notifications.
- **Commandes gardées** : obligation comptable de 10 ans. Il n'y reste qu'un identifiant, sans nom ni email.
- **Consentement** : seul l'envoi d'alertes par centre d'intérêt en dépend ; il se retire dans Notifications.
- **Pas de bandeau cookies** : le site ne dépose ni publicité ni mesure d'audience.

## Conséquences

- L'effacement hors d'Identity prend quelques secondes et dépend de RabbitMQ.
- Un compte administrateur ne se supprime pas seul.
- Les jetons déjà émis restent valables jusqu'à leur expiration (15 min au plus), sans pouvoir être renouvelés.
  Catalog garde l'identifiant des comptes supprimés pour refuser une vente ou un achat pendant ce délai.
- Un compte Stripe qui ne peut pas être fermé tout de suite est signalé dans les logs, à fermer à la main.
- Le nom et le mot de passe se changent dans « Mon compte » ; `UserRenamedEvent` met à jour les copies de Catalog et Chat.
- Les notes reçues sont effacées avec le compte, celles données restent sans nom.
- Restent à faire : purge des commandes après 10 ans, modification de l'email.
