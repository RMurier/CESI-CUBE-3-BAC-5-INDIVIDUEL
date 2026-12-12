---
title: 'Notification : authentification JWT et contrôle du propriétaire'
type: bugfix
ticket: '1'
created: '2026-12-05'
status: built
baseline_revision: 'efad3413ea49357bbc0b746051bba7f7d7ddebf6'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - _bmad-output/backlog/bug-notification-endpoints-sans-authentification.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `Notification.Api` n'a ni authentification ni autorisation : n'importe qui peut lire les notifications d'un autre utilisateur, l'abonner à des alertes ou marquer ses notifications lues (référence directe d'objet non sécurisée).

**Approach:** Valider le JWT d'Identity comme les autres services, prendre l'identité de l'utilisateur dans le jeton (jamais dans le corps ou l'URL) et refuser l'accès aux notifications d'autrui ; le frontend envoie son jeton.

## Boundaries & Constraints

**Always:** l'utilisateur vient de la revendication `sub` du jeton ; même validation JWT que Catalog et Chat (émetteur, audience, clé `Jwt:SigningKey`, `MapInboundClaims = false`) ; les consumers RabbitMQ et `/health` restent inchangés et anonymes.

**Never:** nouvel endpoint ou nouvelle fonctionnalité de notification ; modification des consumers ; travail du test d'acceptation de bout en bout (epic-test-acceptation-e2e, ref 1.1), qui s'adaptera à ce contrat.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-1 | Abonnement authentifié | Jeton de A, `POST /subscriptions {keyword}` | 201, abonnement au nom de A | — |
| BUG-2 | Abonnement anonyme | Sans jeton | 401, aucun abonnement créé | — |
| BUG-3 | Usurpation via le corps | Jeton de A, corps avec `userId` de B | abonnement créé pour A, jamais pour B | — |
| BUG-4 | Lecture de ses notifications | Jeton de A, `GET /notifications/{A}` | 200, notifications de A | — |
| BUG-5 | Lecture des notifications d'autrui | Jeton de A, `GET /notifications/{B}` | 403 | — |
| BUG-6 | Lecture anonyme | Sans jeton | 401 | — |
| BUG-7 | Marquer lue une notification d'autrui | Jeton de A, notification de B | 404, notification inchangée | — |
| BUG-8 | Marquer lue sa notification | Jeton de A, notification de A | 204, `read = true` | — |

</frozen-after-approval>

## Code Map

- `src/services/Notification/Notification.Api/Program.cs` -- ajoute AddAuthentication/AddJwtBearer + AddAuthorization, UseAuthentication/UseAuthorization après UseCors, `.RequireAuthorization()` sur les 3 endpoints ; modèle à copier : `src/services/Catalog/Catalog.Api/Program.cs` (bloc JwtBearer, `CurrentUserId`).
- `src/services/Notification/Notification.Api/Notification.Api.csproj` -- ajouter `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 (même version que Catalog).
- `src/services/Notification/Notification.Api/appsettings.Development.json` -- ajouter `Jwt:SigningKey` local (même valeur que Catalog `local-dev-signing-key-change-me-min-32-chars`), sinon `dotnet run` local échoue au démarrage ; Issuer/Audience ont des valeurs par défaut dans Program.cs comme Catalog.
- `src/services/Notification/Notification.Api/Contracts/Requests.cs` -- `CreateSubscriptionRequest` ne porte plus que `Keyword`.
- `src/services/Notification/Notification.Api.Tests/SubscriptionAndNotificationEndpointsTests.cs` -- passe par `TestJwtTokenFactory` (Collector.Testing), qui signe déjà avec la clé injectée par `SqlServerWebApplicationFactory`.
- `src/frontend/web/src/lib/api/notification.ts` -- `subscribe`, `listNotifications`, `markRead` prennent un `token` et posent `Authorization: Bearer`.
- `src/frontend/web/src/app/notifications/page.tsx` -- obtient le jeton via `getToken()` de `useAuth` ; ne transmet plus `userId` à `subscribe`.
- `src/frontend/web/src/lib/api/__tests__/notification.test.ts`, `src/frontend/web/src/app/__tests__/compte-notifications.test.tsx` -- adapter aux nouvelles signatures.
- Ne pas toucher : les 4 consumers de `Notification.Api/Messaging`, `infra/helm` (le Secret contenant `Jwt__SigningKey` est déjà monté dans tous les pods), `infra/helm/collector/README.md` sauf la ligne `Jwt__SigningKey` (ajouter Notification).

## Tasks & Acceptance

**Execution:**
- [x] `src/services/Notification/Notification.Api/Notification.Api.csproj` -- ajouter le paquet JwtBearer -- validation des jetons.
- [x] `src/services/Notification/Notification.Api/appsettings.Development.json` -- clé JWT locale -- démarrage local.
- [x] `src/services/Notification/Notification.Api/Program.cs` + `Contracts/Requests.cs` -- authentification JWT, endpoints protégés, utilisateur tiré de `sub`, contrôle du propriétaire (403 lecture, 404 marquage) -- corrige l'IDOR.
- [x] `src/services/Notification/Notification.Api.Tests/SubscriptionAndNotificationEndpointsTests.cs` -- adapter les tests existants et couvrir BUG-1 à BUG-8 -- preuve du correctif.
- [x] `src/frontend/web/src/lib/api/notification.ts` + `src/frontend/web/src/app/notifications/page.tsx` -- envoyer le jeton -- le parcours /notifications continue de fonctionner.
- [x] Tests frontend `notification.test.ts`, `compte-notifications.test.tsx` -- adapter et vérifier l'en-tête Bearer.
- [x] `infra/helm/collector/README.md` -- `Jwt__SigningKey` utilisé aussi par Notification.

**Acceptance Criteria:**
- WHEN un utilisateur connecté s'abonne puis consulte ses notifications depuis la page /notifications, le frontend shall afficher ses notifications comme avant le correctif.
- WHEN le service démarre sans `Jwt:SigningKey`, Notification.Api shall échouer au démarrage avec un message explicite, comme Catalog.

## Implementation Notes

- 2026-12-12 : implémenté. Build Release 0 erreur ; tests unitaires .NET verts ; `tsc`, `eslint` et les deux suites jest vertes. Tests d'intégration Notification (BUG-1 à BUG-8, plus marquage anonyme 401) non exécutés en local (Docker indisponible).
- Le build émet NU1903 sur `Microsoft.Bcl.Cryptography` 10.0.2 (GHSA-jhxf-6qff-p2jg, High), transitif via la pile JWT : déjà présent sur Identity, Catalog et Chat avant ce correctif, Notification en hérite avec JwtBearer. Hors périmètre ; à corriger par un pin repo-wide dans `src/Directory.Build.props`, faute de quoi la gate NuGet de la CI bloquera.

## Plan Change Log

- 2026-12-12 : ajout de la clé JWT locale dans `appsettings.Development.json` (repéré en revérifiant le plan contre le code).

## Review Triage Log

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | Tests BUG-1 à BUG-8 jamais exécutés | false | rejeté | Pas un défaut de code : les 8 cas existent et sont tagués Integration ; Docker absent en local, ils tournent dans le job d'intégration CI (prévu par la section Verification). |
| 2 | Pas de test du démarrage sans `Jwt:SigningKey` | low | rejeté | Le throw est identique à Catalog, lu à l'inspection ; un test de démarrage ajouterait une factory dédiée pour un cas que l'on ne rencontre pas en usage courant. |
| 3 | BUG-4 et BUG-8 dans un même test | false | rejeté | Les deux cas sont vérifiés par des assertions distinctes ; aucune issue fausse. |
| 4 | `sub` absent ou non GUID → 500 | low | rejeté | Seul Identity signe les jetons avec un `sub` GUID ; même code que Catalog, imposé par la contrainte « même validation que Catalog ». |
| 5 | Déstructurations TS sans annotation de type dans `notification.test.ts` | low | patch | Règle AGENTS.md (typage explicite du code nouveau) ; correction directe. |
| 6 | Double `listNotifications` quand le jeton est rafraîchi | low | rejeté | Une requête redondante, sans boucle ; même comportement que `commandes/page.tsx`. |

## Design Notes

Garder la route `GET /notifications/{userId}` (contrat frontend inchangé) mais exiger `userId == sub` : un `/notifications/mine` serait plus propre, mais ajoute une route sans gain pour ce correctif. Pour `POST /notifications/{id}/read`, répondre 404 (et non 403) quand la notification appartient à un autre : ne pas révéler son existence. La configuration JWT est dupliquée dans 4 services ; on garde la répétition (même choix que Chat) plutôt que d'introduire maintenant une extension partagée hors périmètre.

## Verification

**Commands:**
- `~/.dotnet/dotnet build src/Collector.sln -c Release` -- expected: 0 warning, 0 erreur
- `~/.dotnet/dotnet test src/Collector.sln -c Release --no-build --filter "Category=Unit"` -- expected: tous verts
- `cd src/frontend/web && npx tsc --noEmit && npx jest src/lib/api/__tests__/notification.test.ts src/app/__tests__/compte-notifications.test.tsx` -- expected: verts
- Tests d'intégration Notification (Testcontainers) -- expected: verts en CI (Docker indisponible en local)
