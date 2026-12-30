---
id: 1
type: bug
title: "Les endpoints de Notification sont accessibles sans authentification"
refined: false
hitl: false
risk: high
severity: P1
---

# Les endpoints de Notification sont accessibles sans authentification

## Description

`Notification.Api` n'enregistre ni authentification ni autorisation : `POST /subscriptions`, `GET /notifications/{userId}` et `POST /notifications/{id}/read` répondent à n'importe quel appelant. Un tiers peut lire les notifications d'un autre utilisateur (titres et prix d'articles suivis), l'abonner à des alertes ou marquer ses notifications comme lues.

## Reproduction

1. Sans en-tête `Authorization`, appeler `GET /api/notifications/notifications/<userId d'un autre compte>` sur l'environnement dev.
2. Observer une réponse 200 avec ses notifications.
3. Sans jeton, appeler `POST /api/notifications/subscriptions` avec le `userId` d'un autre compte : 201.

## Cause hypothesis

Program.cs de Notification n'appelle ni `AddAuthentication`/`AddJwtBearer` ni `RequireAuthorization`, et l'identité de l'utilisateur vient du corps ou de l'URL plutôt que du jeton (référence directe d'objet non sécurisée).

## Notes

- Repéré le 2026-12-05 en lisant le parcours de notification pour l'epic de test d'acceptation. Antérieur à l'initiative soutenance.
- Le test d'acceptation (epic-test-acceptation-e2e) appelle ces endpoints : à mettre à jour si le correctif impose un jeton.
