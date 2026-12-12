# 0029. Confirmation d'email par flux événementiel

- Statut : Accepté
- Date : 2026-10-24

## Contexte

L'utilisateur a demandé la confirmation d'email juste après la mise en place du SMTP (voir
[0028](0028-email-transactionnel-smtp-ovh.md)). Le projet a déjà des patterns pour chaque morceau :
jetons hachés (`RefreshToken`), événement consommé par Notification (`OrderPaidEvent`), purge par DAG
Airflow.

## Décision

- `/auth/register` (Identity) crée un `ConfirmationToken` (même protocole que `RefreshToken` : hash
  seul persisté, 48 h de validité) puis émet `EmailConfirmationRequestedEvent` sur RabbitMQ.
- Notification consomme l'événement et envoie le lien vers `GET /auth/confirm-email?token=...`
  (Identity, réponse HTML directe, pas de redirection vers le frontend).
- `User.IsEmailConfirmed` est mis à jour, mais **rien n'est bloqué** pour un compte non confirmé.
- Purge quotidienne par `collector_purge_confirmation_tokens`, sur le modèle de
  `collector_purge_refresh_tokens`.

## Conséquences

- Aucun nouveau mécanisme : mêmes patterns que l'existant.
- Identity dépend désormais de `Collector.Messaging` et `Collector.Contracts`.
- Le lien public utilise `Identity:PublicBaseUrl`, distinct d'`Identity:InternalBaseUrl` (DNS interne).
- L'email confirmé sert ensuite de condition au rôle Admin (voir [0031](0031-back-office-admin.md)).
