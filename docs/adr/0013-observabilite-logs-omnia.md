# 0013. Logs et alertes applicatives dans Omnia

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Les critères #5 et #6 attendent une observabilité de l'application en fonctionnement. L'utilisateur
opère déjà son propre outil de monitoring, Omnia (omnia-monitoring.com). Le 2026-10-24, un flot de
logs massif, causé par un consumer RabbitMQ qui renvoyait sans limite, a rendu Omnia inaccessible
(journal §13).

## Décision

Les services envoient à **Omnia** les exceptions non gérées, les connexions, les alertes Grafana
relayées et les logs `ILogger` de niveau Warning ou plus. Depuis le 2026-12-04, l'envoi passe par
une file bornée et un plafond de 60 envois par minute (`AddOmniaLogging()`, `Collector.Observability`).

## Conséquences

- Pas de stack de logs à déployer sur le cluster (pas de Loki, voir
  [0023](0023-stack-de-monitoring.md)).
- Le plafond empêche de rejouer l'incident du 2026-10-24 : au-delà, les logs jetés sont résumés en
  un seul log de synthèse, au prix d'une perte de détail pendant un pic.
- Les refus de connexion y sont tracés avec un email haché (HMAC), jamais d'email ni de mot de passe
  en clair (section 8).
- Dépendance à un outil propriétaire de l'utilisateur, hors du dépôt.
