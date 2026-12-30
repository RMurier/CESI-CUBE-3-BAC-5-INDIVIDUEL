# 0005. RabbitMQ comme message broker

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Le fil rouge métier (publication d'un article avec contrôle automatisé avant mise en ligne)
traverse plusieurs services qui ne doivent pas s'appeler en chaîne ni lire la base des autres. Les
consignes demandent aussi une technologie d'expérimentation documentée (phase 1.2.2).

## Décision

**RabbitMQ** porte les événements métier entre services, joint en DNS K8s natif
(`collector-rabbitmq`). Les contrats sont dans `src/shared/Collector.Contracts`, le bus et le
consumer générique dans `src/shared/Collector.Messaging`. Événements : `ArticleSubmitted`,
`ArticleModerationResult`, `ArticlePublished`, `PriceChanged`, `OrderPaid`,
`EmailConfirmationRequested`,
`UserSuspended` (publié par Identity, consommé par Catalog).

## Conséquences

- Moderation n'est pas exposé par Traefik : il ne communique que par RabbitMQ.
- RabbitMQ sert de technologie d'expérimentation documentée pour la phase 1.2.2.
- Un consumer qui renvoie sans limite un message en erreur peut inonder les logs : c'est arrivé le
  2026-10-24 et a été corrigé dans `RabbitMqConsumer` (journal §13).
- Pas d'outbox transactionnelle : un événement dont la publication échoue après le commit est perdu
  (section 12.1, limites connues).
- Les tests d'intégration remplacent le bus par un `FakeEventBus` ; le test d'acceptation fait
  tourner le vrai RabbitMQ (`docker-compose.acceptance.yml`).
