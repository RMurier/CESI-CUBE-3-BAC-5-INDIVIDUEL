# 0001. Backend en C# / .NET uniquement, en microservices

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Collector.shop est réalisé par un seul développeur, en un à deux mois, et doit montrer un découpage
en services (critère grille #2). Une stack polyglotte a d'abord été envisagée : C# majoritaire,
Next.js, et un service Python/Django « pour la performance ». Ce dernier argument ne tenait pas :
Django n'est pas un choix pertinent pour la performance brute (journal §13, 2026-10-11).

## Décision

Tout le backend est écrit en **C# / ASP.NET Core**, découpé en microservices : Identity, Catalog,
Chat, Notification et Moderation (`src/services/`), avec des briques partagées dans `src/shared/`.
Aucun service Python.

## Conséquences

- Une seule chaîne d'outils côté serveur (SDK, tests xUnit, analyse Sonar, Dockerfiles au même
  modèle), plus simple à maintenir seul.
- Les contrats d'événements RabbitMQ sont des types C# partagés (`Collector.Contracts`) plutôt
  qu'un schéma neutre : un service écrit dans un autre langage devrait les redéfinir.
- Le projet ne montre pas de persistance ni de langage polyglotte ; le découpage repose sur les
  frontières de services, pas sur la diversité technique.
