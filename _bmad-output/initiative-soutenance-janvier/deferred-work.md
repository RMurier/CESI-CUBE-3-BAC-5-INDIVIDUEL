# Deferred work

- source_plan: `_bmad-output/initiative-soutenance-janvier/tickets/epic-test-acceptation-e2e/tickets/story-fil-rouge-en-ci-plan.md`
  summary: Ajouter la catégorie de test `Acceptance` (job test-acceptance, exclue de sonar) à la règle « Running and verifying » d'AGENTS.md.
  evidence: AGENTS.md dit encore que seuls `Unit` et `Integration` tournent en CI, alors que `Category=Acceptance` tourne désormais dans le job test-acceptance.

- source_plan: `_bmad-output/initiative-soutenance-janvier/plan-photos-article.md`
  summary: Le contrôle automatique ne regarde pas le contenu des photos.
  evidence: ArticleSubmittedEvent ne transporte aucune photo ; seuls le format, le poids et le nombre sont vérifiés par Catalog.

- source_plan: `_bmad-output/initiative-soutenance-janvier/plan-sql-instance-unique.md`
  summary: Corriger le commentaire d'Identity.Api/appsettings.Development.json sur l'origine de ConnectionStrings__Default.
  evidence: Il cite le Secret Infisical ; le chart construit désormais la chaîne à partir de MSSQL_PASSWORD__identity.

- source_plan: `_bmad-output/initiative-soutenance-janvier/plan-envoi-reception-versement.md`
  summary: Réessayer par Airflow les versements au vendeur qui ont échoué.
  evidence: SellerPaymentReleaser n'est rappelé qu'à l'ouverture du portefeuille ; un vendeur qui ne se connecte pas attend.

- source_plan: `_bmad-output/initiative-soutenance-janvier/plan-articles-rgpd-messages.md`
  summary: Garantir la publication des événements (table outbox ou confirmations RabbitMQ), surtout UserDeletedEvent.
  evidence: RabbitMqEventBus publie sans confirmation ; un message perdu laisse les données d'un compte supprimé dans Catalog, Chat et Notification.

- source_plan: `_bmad-output/initiative-soutenance-janvier/plan-articles-rgpd-messages.md`
  summary: Purger par Airflow les commandes de plus de 10 ans et réessayer la fermeture des comptes Stripe restants.
  evidence: ADR 0034 ; aucune tâche planifiée ne le fait.
