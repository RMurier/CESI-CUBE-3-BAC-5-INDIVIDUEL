# 0035. Mot de passe oublié : lien de 15 minutes par email

- Statut : Accepté
- Date : 2026-12-31

## Contexte

Une personne qui perdait son mot de passe perdait son compte.

## Décision

- `POST /auth/forgot-password` répond toujours la même chose, que le compte existe ou non, et envoie au plus un email par
  minute et par compte. Identity publie `PasswordResetRequestedEvent`, Notification envoie le lien.
- Le jeton est tiré au hasard. La base ne garde que son hash et sa **date limite, 15 minutes après la demande**. Cette date est
  relue à l'utilisation : la sécurité ne dépend pas de la purge.
- Un lien sert une seule fois, et une nouvelle demande annule la précédente.
- Le jeton est placé après le `#` de l'adresse : il n'atteint aucun journal d'accès.
- Changer le mot de passe ferme toutes les sessions et annule un lien en attente. Depuis « Mon compte », l'appareil utilisé reste connecté.
- Le DAG Airflow `collector_purge_password_reset_tokens` supprime **une fois par jour** les jetons expirés.

## Conséquences

- Un jeton expiré reste en base un jour au plus, inutilisable.
- Un jeton d'accès (JWT) déjà émis reste valable 15 minutes au plus après le changement.
- Le jeton passe en clair dans RabbitMQ, comme celui de confirmation d'email : le broker n'est joignable que dans le cluster.
- Sans SMTP configuré, le lien est écrit dans les logs de Notification, pour le développement.
