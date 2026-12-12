---
title: 'Test d''acceptation du fil rouge article → modération → notification en CI'
type: feature
ticket: '1'
created: '2026-12-12'
status: built
baseline_revision: '85d30f2cc696bd379901baa6ac416f2635b08c63'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - docker-compose.yml
  - .github/workflows/pipeline.yml
  - _bmad-output/initiative-soutenance-janvier/tickets/epic-test-acceptation-e2e/tickets/story-fil-rouge-en-ci.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** E01-REQ-01, E01-REQ-02, E01-REQ-03, E01-REQ-04, E01-REQ-05, E01-REQ-06, E01-REQ-07, E01-REQ-08, INV-1, INV-2

**Problem:** Le parcours métier démontré en soutenance (un article conforme est publié et notifie l'acheteur abonné, un article suspect est rejeté sans notification) n'est prouvé par aucun test sur les vrais services reliés par RabbitMQ ; une régression de la chaîne d'événements passerait la CI.

**Approach:** Un compose dédié aux tests démarre les images Docker de Identity, Catalog, Moderation et Notification avec un vrai RabbitMQ et une instance SQL Server unique (une base par service) ; un projet de tests .NET `Category=Acceptance` joue le parcours par HTTP avec de vrais comptes ; un job CI bloquant l'exécute avant build-and-push.

## Boundaries & Constraints

**Always:** INV-1 (un échec du job bloque build-and-push et les déploiements) ; INV-2 (rien de nouveau à héberger ou opérer : compose éphémère sur le runner) ; jetons obtenus par `/auth/register` puis `/auth/login` d'Identity (E01-REQ-06) ; chaque attente asynchrone est bornée à 60 s et son échec nomme l'étape (E01-REQ-07) ; données uniques par exécution (suffixe aléatoire dans emails, mots-clés et titres) pour qu'aucun test ne dépende d'un autre.

**Décision (2026-12-12, utilisateur) :** la catégorie est créée par un vrai compte Admin. `Admin__Emails` du compose désigne l'email d'un compte de test ; le test l'inscrit, lit le lien de confirmation dans `docker compose logs notification` (ligne `[EMAIL STUB] À user {userId}` du `LoggingEmailSender`), l'ouvre (`GET /auth/confirm-email?token=…`), se reconnecte pour obtenir le rôle Admin, puis appelle `POST /categories`. Aucune insertion SQL ni boîte mail de test.

**Never:** modifier `docker-compose.yml` (dev local), les tests unitaires ou d'intégration existants, ou l'isolation SQL par service de dev/uat/prod ; ajouter un endpoint ou un mode « test » dans un service ; fabriquer un jeton (`TestJwtTokenFactory` interdit ici) ; inclure le frontend ou Chat dans le compose.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-01/02/06 | Publication et notification | Acheteur abonné au mot-clé « Figurine-{run} » ; vendeur soumet « Figurine-{run} Zelda » à 40 € | Article présent dans `GET /articles` ; notification in-app de l'acheteur citant ce titre | Échec nommant « publication » ou « notification » après 60 s |
| E01-REQ-03/04 | Rejet par la modération | Même abonné ; vendeur soumet « Figurine-{run} rare » à 60 000 € | `GET /articles/{id}` : statut Rejected, `rejectionReason` non vide ; aucune notification de l'abonné ne cite ce titre | Échec nommant « modération » après 60 s |
| E01-REQ-07 | Étape manquante | Consumer de publication arrêté (`docker compose stop notification`) | Le test échoue en ≤ 60 s avec un message nommant l'étape « notification » | Vérification manuelle locale |
| E01-REQ-05/08, INV-1 | Gate CI | PR ou push backend | Job « Tests d'acceptation » exécuté ; s'il échoue, build-and-push, scan-images et deploy-* sont sautés | — |

</frozen-after-approval>

## Code Map

- `docker-compose.acceptance.yml` (nouveau, racine) -- services `sql` (mssql 2022, healthcheck `sqlcmd`), `rabbitmq` (`rabbitmq:4-management`, utilisateur non-`guest` via `RABBITMQ_DEFAULT_USER/PASS` : `guest` est refusé hors localhost, healthcheck `rabbitmq-diagnostics -q ping`), `identity`, `catalog`, `moderation`, `notification` construits avec `build: { context: ., dockerfile: src/services/<X>/<X>.Api/Dockerfile }`, `depends_on: condition: service_healthy` (les consumers ne réessaient pas la connexion RabbitMQ : `RabbitMqConsumer.ExecuteAsync` lève et arrête l'hôte). Ports exposés sur l'hôte : identity 5101, catalog 5102, moderation 5103, notification 5104, rabbitmq management 15672, sql 14330.
- Config par service (variables d'environnement) : `ConnectionStrings__Default` (`Server=sql,1433;Database=<service>;User Id=sa;Password=…;TrustServerCertificate=True`, `EnsureCreated` crée la base), `Jwt__SigningKey`/`Jwt__Issuer`/`Jwt__Audience` (identiques partout), `RabbitMq__HostName=rabbitmq`, `RabbitMq__UserName/Password`, `Cors__FrontendOrigin=http://localhost:3000`, `RateLimiting__AuthPermitLimit=100` (Identity, défaut 10/min). Identity : `Admin__Emails=<email admin de test>`. Notification : `Identity__PublicBaseUrl=http://localhost:5101` (le lien doit être ouvrable depuis l'hôte) et `Identity__InternalBaseUrl=http://identity:8080`. Sans `Omnia:BaseUrl`, `Smtp:Host`, `Stripe:*` : stubs déjà prévus (log). Valeurs de test en clair, comme `docker-compose.yml`.
- `src/tests/Collector.Acceptance.Tests/` (nouveau projet xUnit, ajouté à `src/Collector.sln`) -- `[Trait("Category", "Acceptance")]` ; URLs lues depuis `ACCEPTANCE_<SERVICE>_URL` avec défauts localhost ci-dessus ; aucune référence aux projets des services (contrat HTTP seulement, DTO locaux minimaux).
- Parcours HTTP à jouer : `POST /auth/register {email, password, displayName}` → `POST /auth/login` → `{accessToken}` ; vendeur : `POST /auth/become-seller` puis re-login ; `POST /shops {name, description}` ; `POST /shops/{id}/articles {title, description, price, shippingCost, categoryId}` (catégorie existante exigée, `POST /categories` réservé au rôle Admin) ; Moderation rejette si `price > 50 000` (`AutomatedModerationRules`) ; Catalog passe l'article à `Published`/`Rejected` (`ModerationResultConsumer`) ; `GET /articles` ne liste que `Published` ; `GET /articles/{id}` donne `status` et `rejectionReason` ; Notification : `POST /subscriptions {keyword}` et `GET /notifications/{userId}` avec Bearer (correctif 81a0415), correspondance `Title.Contains(Keyword)`.
- Course au démarrage : avant le premier test, attendre `/health/ready` des 4 services puis, via `GET /api/queues` de la console RabbitMQ, les files `moderation.article-submitted`, `catalog.article-moderation-result`, `notification.article-published` (un événement publié avant la liaison de sa file est perdu).
- `.github/workflows/pipeline.yml` -- nouveau job `test-acceptance` (`needs: changes`, même condition `if` que `test-backend-unit`) : `docker compose -f docker-compose.acceptance.yml up -d --build --wait`, `dotnet test … --filter "Category=Acceptance"`, `docker compose logs` en cas d'échec, `down -v` en `always()`. Ajouter `test-acceptance` aux `needs` de `build-and-push` et de `sonar`. Le job `sonar` lance `dotnet test` sans filtre : lui ajouter `--filter "Category!=Acceptance"`.
- Ne pas toucher : Dockerfiles (le projet de tests n'est référencé par aucun), services, `docker-compose.yml`, `.runsettings`.

## Tasks & Acceptance

**Execution:**
- [x] `docker-compose.acceptance.yml` -- compose de test décrit dans le Code Map -- services réels + RabbitMQ réel (E01-REQ-05).
- [x] `src/tests/Collector.Acceptance.Tests/Collector.Acceptance.Tests.csproj` + `src/Collector.sln` -- projet xUnit sans référence de service -- isole le contrat HTTP.
- [x] `src/tests/Collector.Acceptance.Tests/AcceptanceEnvironment.cs` -- URLs, `HttpClient` par service, attente santé + files RabbitMQ, helper `WaitUntilAsync(step, condition, 60 s)` qui échoue avec `"Étape « {step} » non observée en 60 s"` -- E01-REQ-07.
- [x] `src/tests/Collector.Acceptance.Tests/AdminBootstrap.cs` -- compte Admin réel : inscription, lien de confirmation lu dans `docker compose logs notification` (sondage 60 s, étape « confirmation email »), confirmation, re-login, `POST /categories` ; catégorie partagée par les tests de la classe -- décision catégorie.
- [x] `src/tests/Collector.Acceptance.Tests/ArticleModerationNotificationTests.cs` -- deux tests de la matrice (publication + notification ; rejet sans notification), comptes créés par Identity -- E01-REQ-01 à 04, 06.
- [x] `.github/workflows/pipeline.yml` -- job `test-acceptance`, ajout aux `needs` de build-and-push et sonar, filtre `Category!=Acceptance` dans sonar -- E01-REQ-08, INV-1.
- [x] `README.md` -- §6 Stratégie de tests et §12.1 étape 5 : cocher le test d'acceptation, commande locale -- documente le 3ᵉ type de test.

**Acceptance Criteria:**
- WHEN un développeur lance `docker compose -f docker-compose.acceptance.yml up -d --build --wait` puis `dotnet test src/Collector.sln --filter "Category=Acceptance"`, les deux tests shall passer.
- WHEN les jobs unitaires, intégration et sonar tournent, ils shall n'exécuter aucun test `Category=Acceptance`.
- WHILE le job « Tests d'acceptation » tourne sur un runner GitHub, sa durée shall rester sous 10 minutes.

## Implementation Notes

- File RabbitMQ `notification.email-confirmation-requested` ajoutée à l'attente de démarrage (avec `consumers > 0`) : l'inscription de l'admin publie cet événement, perdu si sa file n'est pas encore liée.
- `WaitUntilAsync` est statique (`AcceptanceEnvironment.WaitUntilAsync`, CA1822) ; surcharge booléenne pour les sondes santé/files.
- Lien de confirmation : marqueur `[EMAIL STUB] À user {userId}`, repli sur l'id seul si le formateur de log échappe les caractères non ASCII ; jeton extrait par regex sur les caractères d'`Uri.EscapeDataString`.
- Compose réutilisé sans `down -v` : l'admin existe déjà (409) ; le test se reconnecte et exige le rôle Admin, sinon échec explicite demandant `down -v`.
- `paths-filter` backend : ajout de `src/tests/**` et `docker-compose.acceptance.yml` pour qu'une PR qui ne touche que le test d'acceptation l'exécute. Job `timeout-minutes: 15`, `--wait-timeout 300`.
- Vérifié localement : build Release 0 avertissement, tests Unit verts (aucun test Acceptance lancé), YAML du pipeline valide, et sans environnement les tests échouent en ~60 s avec « Étape « démarrage de Identity » non observée en 60 s ». Docker indisponible en local : parcours complet et `docker compose config -q` non exécutés.

## Plan Change Log

## Review Triage Log

Passe 1 (quick) : 1 medium, 4 low, 1 false, 1 hors code.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | Healthcheck RabbitMQ `ping` vert avant l'ouverture du port AMQP ; les consumers ne réessaient pas | medium | patch | `ping` ne vérifie que le nœud Erlang ; `RabbitMqConsumer.ExecuteAsync` se connecte une fois et arrête l'hôte en cas d'échec, aucune `restart:` : CI instable. Remplacé par `check_port_connectivity`. |
| 2 | Arrêter Notification fait échouer l'étape « démarrage de Notification » et non « notification » | false | rejeté | E01-REQ-07 exige un échec en 60 s nommant l'étape manquante : le message nomme bien le service manquant ; arrêter le conteneur supprime aussi sa santé, ce que la fixture détecte avant le parcours. |
| 3 | Durée < 10 min non mesurée ; sonar attend désormais test-acceptance | low | rejeté | Aucun défaut de code : `needs` de sonar demandé par le plan ; la durée se lit sur le premier run GitHub Actions (check manuel du plan). |
| 4 | Erreurs de `docker compose logs` contournent le nommage d'étape | low | rejeté | Docker absent ou compose introuvable rend tout le test impossible ; l'exception est explicite. Peu probable en usage courant, le correctif ajoute des branches. |
| 5 | Commentaires d'en-tête du pipeline périmés | low | patch | Deux phrases contredisent le schéma juste au-dessus ; correction directe. |
| 6 | AGENTS.md ne cite que Unit et Integration | low | defer | Le correctif modifie un fichier d'instructions d'agent : différé. |
| 7 | Port 15672 en conflit avec la pile de dev locale | low | rejeté | La pile d'acceptation réutilise aussi les ports 5101-5104 des services de dev : elle tourne seule par conception ; correctif plus large qu'une correction directe. |

## Design Notes

Une seule instance SQL Server pour les 5 bases et un compose dédié : décisions de l'epic (2026-12-05). Le test ne lit aucune base : il observe tout par HTTP, comme le jury. Les statuts sont attendus par sondage (`WaitUntilAsync`, intervalle 1 s) plutôt que par un délai fixe, pour que le test soit rapide quand tout va bien et explicite quand une étape manque.

```csharp
ArticleView article = await env.WaitUntilAsync("publication", async () =>
    (await catalog.GetFromJsonAsync<List<ArticleView>>("/articles"))!.SingleOrDefault(a => a.Id == articleId));
```

## Verification

**Commands:**
- `~/.dotnet/dotnet build src/Collector.sln -c Release` -- expected: 0 avertissement, 0 erreur
- `~/.dotnet/dotnet test src/Collector.sln -c Release --no-build --filter "Category=Unit"` -- expected: verts, aucun test Acceptance lancé
- `docker compose -f docker-compose.acceptance.yml config -q` -- expected: compose valide (si Docker disponible)
- `python3 -c "import yaml,sys; yaml.safe_load(open('.github/workflows/pipeline.yml'))"` -- expected: YAML valide

**Manual checks (if no CLI):**
- Docker indisponible en local : le job CI « Tests d'acceptation » doit être vert sur le push, et son échec doit sauter build-and-push (vérifier dans le run GitHub Actions).
