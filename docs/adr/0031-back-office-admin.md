# 0031. Back-office admin dans le frontend existant

- Statut : Accepté
- Date : 2026-12-04

## Contexte

Le contexte métier prévoit un back-office admin : gestion des catégories (lui seul peut en créer),
suppression d'articles et de vendeurs hors charte, modération du chat (README §1). La revue
BMAD a tranché les points ouverts : pas de destruction de données liées à des commandes, et une
liste d'admins pilotée par la configuration plutôt que par un endpoint d'élévation.

## Décision

- Pages **`/admin` du frontend existant**, avec garde de rôle ; pas d'application séparée.
- Admins déclarés par `Admin__Emails` (Infisical) ; le rôle n'est accordé qu'à un email
  **confirmé** et il est recalculé à chaque connexion.
- « Suppression vendeur » = **suspension réversible** : connexion bloquée, articles en vente
  retirés (statut `Removed`), paiements Stripe en cours expirés ; la réactivation ne remet pas les
  articles en vente.
- Articles et messages retirés en suppression douce : historique et commandes conservés.

## Conséquences

- Aucun déploiement supplémentaire : le back-office suit le cycle du frontend.
- Aucun endpoint ne permet de devenir admin ; changer la liste passe par Infisical.
- Les commandes et leur historique restent cohérents après une suspension.
- Le site interroge `POST /auth/session` toutes les 30 s et au retour sur l'onglet : un compte suspendu est
  déconnecté et voit un message avec l'adresse de contact, le même qu'à la connexion.
- Limite : le JWT d'accès d'un compte suspendu reste accepté par les API jusqu'à 15 min, pour qui appelle
  hors du site (voir [0004](0004-authentification-jwt-maison.md)).
