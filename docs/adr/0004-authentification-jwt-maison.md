# 0004. Authentification par JWT maison (pas Keycloak)

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Le critère grille #8 exige au moins deux bonnes pratiques de sécurité dans le POC lui-même.
Keycloak a été écarté au profit d'un JWT maison : c'est un choix de l'utilisateur, à documenter
comme solution de sécurité minimale pour ce critère.

## Décision

Le service **Identity** émet ses propres JWT ; **chaque service vérifie lui-même** le jeton
(Traefik ne fait que TLS et routage), avec des policies par rôle (acheteur, vendeur, admin).

## Conséquences

- Pas de point de défaillance central pour la validation : un service reste protégé même si un
  autre tombe.
- La sécurité de l'authentification est à la charge du projet, d'où les renforcements ajoutés
  ensuite (section 8) : JWT d'accès de 15 min, refresh tokens opaques à usage unique (hash SHA-256
  seul stocké) avec détection de rejeu, `/auth/logout`, rate limiting par IP sur `/auth/*`,
  traçage des connexions refusées dans Omnia.
- `MapInboundClaims = false` est requis sur chaque `AddJwtBearer` pour lire le claim `sub` ; son
  absence a causé des 500 dans trois services (journal §13, 2026-10-16).
- Limite assumée : le JWT d'accès n'est pas révocable avant expiration ; un compte suspendu peut
  encore agir jusqu'à 15 min (section 12.1, limites connues).
- La solution est documentée comme la solution de sécurité minimale du critère #8.
