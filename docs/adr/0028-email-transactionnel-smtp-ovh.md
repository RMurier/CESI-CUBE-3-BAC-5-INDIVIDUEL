# 0028. Email transactionnel par SMTP OVH

- Statut : Accepté
- Date : 2026-10-24

## Contexte

Notification envoyait les emails par un stub (`IEmailSender`) qui se contentait de les journaliser.
L'hébergeur de l'utilisateur, OVH, fournit déjà un SMTP. Notification ne connaît que l'identifiant
des utilisateurs et ne lit pas la base d'Identity.

## Décision

- `SmtpEmailSender` dans Notification.Api, configuré par `Smtp__Host/Port/User/Password/From` dans
  Infisical.
- L'email du destinataire est résolu par un endpoint interne d'Identity,
  `GET /internal/users/{id}/email`, protégé par le même mécanisme `X-Maintenance-Key` que les
  endpoints Airflow.
- Secret absent : retour à `LoggingEmailSender`, qui journalise seulement.

## Conséquences

- Pas de nouveau fournisseur à intégrer.
- Notification ne lit jamais la base d'Identity : il passe par son API interne.
- Un environnement sans configuration SMTP fonctionne quand même, emails en logs seulement.
- Clés SMTP à renseigner dans Infisical pour chaque environnement.
