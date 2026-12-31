---
title: 'Messages entre acheteur et vendeur'
type: 'feature'
ticket: ''
created: '2026-12-31'
status: 'built'
baseline_revision: 'b3f9db7'
route: 'oneshot'
route_source: 'pinned'
risk: 'medium'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Le service de chat existe, mais aucune page ne permet d'écrire au vendeur d'un article. De plus, tout utilisateur
connecté pouvait lire ou écrire dans n'importe quelle conversation dont il connaissait l'identifiant.

**Approach:** Comme sur Vinted : un bouton sur la page de l'article ouvre une conversation avec le vendeur ; une page
« Messages » liste les échanges et leurs messages non lus ; le fil se met à jour en direct. Seuls les deux participants y ont accès.

</frozen-after-approval>

## Implementation Notes

- Table `Conversations` (une par article et acheteur, index unique), ajoutée aussi par `ChatSchemaUpgrades`.
- Le vendeur vient de Catalog (`GET /articles/{id}/seller`), jamais du navigateur.
- Le hub ne fait plus que pousser, à l'utilisateur du jeton : `JoinConversation` et `SendMessage` sont supprimés (aucun client ne les utilisait).
- Actualisation toutes les 20 s en secours si le WebSocket est bloqué.
- Chat passe de 2 pods à 1 en production : sans bus SignalR, le direct ne traverse pas les pods.
- Les anciens messages de test, sans conversation, restent visibles du seul back-office.

## Review Triage Log

- Corrigé (élevé) : deux onglets ouverts rejouaient le jeton de renouvellement, donc déconnexion partout. Verrou entre onglets et reprise de la session enregistrée.
- Corrigé (moyen) : compteur du menu en retard pendant la lecture. Événement `ConversationRead`.
- Corrigé (moyen) : un message jamais affiché pouvait être marqué lu. La lecture s'arrête au dernier message affiché.
- Corrigé (moyen) : direct arrêté pour de bon après une coupure. Reconnexion sans limite.
- Corrigé (faible) : mise à niveau SQL interrompue, texte tapé pendant l'envoi, réponse ancienne qui écrase la nouvelle, types explicites.

## Verification

- Frontend : suite Jest complète verte, `tsc` et ESLint sans erreur.
- .NET : build sans avertissement, tests unitaires verts ; tests d'intégration (SQL Server, SignalR) en CI.
