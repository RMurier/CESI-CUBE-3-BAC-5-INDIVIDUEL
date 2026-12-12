---
title: 'Identity : tracer les connexions refusées dans Omnia'
type: feature
ticket: '1'
created: '2026-12-12'
status: built
baseline_revision: 'b37ea2b6b42601f3daf2b7778242c08a6e2a8f0d'
route: full
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - _bmad-output/initiative-soutenance-janvier/tickets/epic-tracage-connexions/tickets/story-echecs-connexion-omnia.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** E02-REQ-01, E02-REQ-02, E02-REQ-03, E02-REQ-04, E02-REQ-05, E02-REQ-06, INV-3

**Problem:** Seules les connexions réussies sont visibles dans Omnia (`TrackLoginAsync`) : un mot de passe faux, un compte suspendu ou une rafale bloquée par la limite de débit ne laissent aucune trace exploitable, ce qui empêche de repérer une attaque par force brute.

**Approach:** Identity journalise chaque refus de connexion en `Warning` avec sa cause et un identifiant d'email haché ; le pont `AddOmniaLogging` existant (logs ≥ Warning, plafond 60/min) les transmet à Omnia sans nouveau client ni nouvel appel direct.

## Boundaries & Constraints

**Always:** INV-3 et E02-REQ-05 : ni l'email ni le mot de passe en clair dans le message journalisé ; causes exactes « identifiants invalides », « compte suspendu », « limite atteinte » (E02-REQ-04) ; même identifiant haché pour un même email, quelle que soit la casse ou les espaces autour (E02-REQ-06).

**Never:** changer les codes HTTP de `/auth/login` (401, 403, 429) ou la fenêtre du rate limiter ; toucher au suivi des connexions réussies (`TrackLoginAsync`) ; appeler `IOmniaClient.SendLogAsync` directement (on perdrait le plafond par minute qui protège Omnia d'une rafale).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-01/04/06 | Mot de passe faux | Compte existant, mauvais mot de passe | 401 ; un log Warning « identifiants invalides » portant le hash de l'email | — |
| E02-REQ-01 | Email inconnu | Email jamais inscrit | 401 ; un log Warning « identifiants invalides » portant le hash | — |
| E02-REQ-02 | Compte suspendu | Bon mot de passe, `IsSuspended = true` | 403 ; un log Warning « compte suspendu » portant le hash | — |
| E02-REQ-03 | Limite atteinte | Limite abaissée à 3, 5 tentatives | 429 ; un log Warning « limite atteinte » portant le hash de l'email tenté | Corps illisible : log sans hash, jamais d'exception |
| E02-REQ-05, INV-3 | Tous les cas | — | Ni l'email ni le mot de passe dans le message | — |
| E02-REQ-06 | Même email, casse différente | « Bob@X.fr » puis « bob@x.fr  » | Même hash | — |

</frozen-after-approval>

## Code Map

- `src/services/Identity/Identity.Api/Infrastructure/LoginFailureLog.cs` (nouveau) -- `EmailHash(string email, string key)` : HMAC-SHA256 de `email.Trim().ToLowerInvariant()` avec la clé `Jwt:SigningKey`, 16 premiers caractères hexadécimaux minuscules ; méthodes de log `[LoggerMessage]` (niveau Warning) pour les trois causes, message de la forme `Connexion refusée : {Cause} (email {EmailHash})`. Catégorie de logger dédiée `Identity.LoginFailures` (le pont Omnia préfixe déjà par le service).
- `src/services/Identity/Identity.Api/Program.cs` -- `/auth/login` (l. ~163) : injecter `ILoggerFactory` ou `ILogger<LoginFailureLog>`, journaliser avant `Results.Unauthorized()` et avant le `Results.Problem(403)` ; `AddRateLimiter` (l. ~86) : ajouter `options.OnRejected` qui journalise « limite atteinte » ; pour `/auth/login` seulement, lire le corps (`ReadFromJsonAsync<LoginRequest>`, dans un `try` qui avale `JsonException`/`BadHttpRequestException`) pour calculer le hash ; autres routes de la politique `auth` : log avec la route, sans hash. La clé vient de `builder.Configuration["Jwt:SigningKey"]`, déjà exigée au démarrage.
- `src/shared/Collector.Observability/OmniaLogging.cs` -- à lire, ne pas modifier : `OmniaLoggerProvider` met en file (`OmniaLogBuffer`, singleton DI, `Reader` public) chaque log ≥ `Omnia:LogMinLevel` ; `OmniaLogForwarder` (hosted service) les envoie.
- `src/services/Identity/Identity.Api.Tests/IdentityApiFactory.cs` + `SqlServerWebApplicationFactory` -- la factory retire tous les `IHostedService` : le forwarder ne tourne pas en test, donc les tests lisent directement `OmniaLogBuffer.Reader` (`TryRead`) pour constater ce qui part vers Omnia.
- `src/services/Identity/Identity.Api.Tests/RefreshTokenAndRateLimitTests.cs` -- modèle du test de limite (`WithWebHostBuilder` + `RateLimiting:AuthPermitLimit = 3`).

## Tasks & Acceptance

**Execution:**
- [x] `src/services/Identity/Identity.Api/Infrastructure/LoginFailureLog.cs` -- hash d'email et logs typés -- E02-REQ-04, 05, 06.
- [x] `src/services/Identity/Identity.Api/Program.cs` -- journaliser les trois refus (login 401, login 403, `OnRejected` 429) -- E02-REQ-01, 02, 03.
- [x] `src/services/Identity/Identity.Api.Tests/LoginFailureLogTests.cs` (`Category=Unit`) -- hash stable malgré casse et espaces, différent pour deux emails, ne contient pas l'email -- E02-REQ-06.
- [x] `src/services/Identity/Identity.Api.Tests/LoginFailureTrackingTests.cs` (`Category=Integration`) -- les quatre premières lignes de la matrice via `OmniaLogBuffer`, plus l'absence de l'email et du mot de passe dans chaque message -- E02-REQ-01 à 05.
- [x] `README.md` -- §8 Sécurité : une ligne sur le traçage des échecs de connexion dans Omnia (cause, email haché, plafond 60/min).

**Acceptance Criteria:**
- WHEN une rafale de connexions refusées dépasse 60 par minute, Identity shall n'envoyer à Omnia que 60 logs puis un log de synthèse (comportement existant du forwarder, inchangé).
- WHEN une connexion réussit, Identity shall continuer d'appeler `TrackLoginAsync` comme avant.

## Implementation Notes

- Clé HMAC prise dans `jwtOptions.SigningKey` (même valeur que `Jwt:SigningKey`, déjà lue au démarrage).
- `OnRejected` avale aussi `InvalidOperationException` (content-type non JSON) et `IOException`, en plus de `JsonException`/`BadHttpRequestException`. Sans email exploitable, le log porte la route (`Connexion refusée : limite atteinte (route /auth/login)`).
- `CA1308` supprimé localement sur `EmailHash` : `ToLowerInvariant` est voulu par le plan (forme canonique d'un email).
- Test d'intégration en plus : corps illisible sous limite → 429 et log sans hash, sans exception.

## Plan Change Log

## Review Triage Log

Passe 1 (quick) : 2 medium, 4 low, 1 false.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | `OperationCanceledException` (client déconnecté pendant la lecture du corps) s'échappe de `OnRejected` | medium | patch | Le filtre `catch` ne la liste pas ; elle remonte au middleware d'exceptions placé avant `UseRateLimiter`, contraire à « jamais d'exception » (E02-REQ-03). Ajoutée au filtre. |
| 2 | Le corps entier d'une requête rejetée est lu (jusqu'à ~30 Mo) | medium | patch | Le rejet anti force brute devient coûteux pour un corps fourni par l'attaquant. Lecture limitée aux corps déclarés ≤ 4 Ko. |
| 3 | `/auth/login/` (slash final) échappe au hash | low | patch | Comparaison exacte sur le chemin alors que le routage accepte le slash final ; correction directe (slash final retiré). |
| 4 | Rejets de `/auth/register` et `/auth/refresh` sans hash, README imprécis | low | patch | La politique `auth` couvre ces routes, journalisées avec la route comme le plan le prévoit ; seul le README promet un hash partout : reformulé. |
| 5 | Aucun test Identity ne vérifie `TrackLoginAsync` après succès | low | rejeté | Le chemin de succès n'est pas modifié (seule la signature gagne un paramètre) ; ajouter un faux client pour cela dépasse une correction directe. |
| 6 | Tests via `OmniaLogBuffer` et non un faux `IOmniaClient` | false | rejeté | Choix explicite du Code Map : la factory retire le forwarder ; le plafond 60/min est couvert par les tests existants de Collector.Observability. |
| 8 | (vérification après patch) Le test de limite envoyait le corps en chunked via `PostAsJsonAsync`, sans `Content-Length` : après le patch 2, il n'aurait plus trouvé de hash | low | patch | Le test envoie désormais un `StringContent` de taille déclarée, comme un navigateur. |
| 7 | Le test du corps illisible ne vérifie pas l'absence de hash | low | patch | Assertion ajoutée (`(email ` absent du message). |

## Design Notes

Hash avec clé plutôt que SHA-256 nu : un SHA-256 d'email se retrouve par dictionnaire, et l'identifiant resterait alors une donnée personnelle. `Jwt:SigningKey` existe déjà dans chaque environnement, ce qui évite un nouveau secret Infisical ; conséquence assumée : le même email donne un hash différent en dev, uat et prod, ce qui est sans gêne puisqu'on corrèle à l'intérieur d'un environnement.

Passer par `ILogger` et non par `IOmniaClient` : le pont existant applique déjà le niveau minimal et le plafond par minute, ce qui couvre le « Done when » de l'epic sans code de plus.

```csharp
[LoggerMessage(Level = LogLevel.Warning, Message = "Connexion refusée : {Cause} (email {EmailHash})")]
static partial void LoginRefused(ILogger logger, string cause, string emailHash);
```

## Verification

**Commands:**
- `~/.dotnet/dotnet build src/Collector.sln -c Release` -- expected: 0 avertissement, 0 erreur
- `~/.dotnet/dotnet test src/services/Identity/Identity.Api.Tests -c Release --no-build --filter "Category=Unit"` -- expected: verts, dont `LoginFailureLogTests`
- Tests d'intégration Identity (Testcontainers) -- expected: verts en CI (Docker indisponible en local)
