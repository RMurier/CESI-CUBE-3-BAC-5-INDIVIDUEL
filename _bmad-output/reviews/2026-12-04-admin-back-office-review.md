# Triage — revue BMAD feat/admin-back-office (514d4db)

failed_layers: (aucune)

## Raw findings (verdict + evidence)

- R1 blind-hunter — Rôle Admin revendicable par quiconque s'inscrit le premier avec un email de Admin:Emails (aucune preuve de possession). [Program.cs /auth/register, AdminOptions.ApplyTo] — HIGH : IsEmailConfirmed n'est vérifié nulle part ; exposition de sécurité.
- R2 blind-hunter — Retirer un email de Admin:Emails ne retire jamais le rôle. — MEDIUM : IsAdmin persisté, ApplyTo ne fait que l'accorder.
- R3 blind-hunter — Paiement terminé après retrait → article Removed repasse Sold, vendeur payé. [OrderEndpoints.cs:139-143] — HIGH : vérifié, `article.Status = Sold` sans condition.
- R4 blind-hunter — PUT /articles/{id}/price sur article Removed + PriceChangedEvent. — MEDIUM : aucun contrôle de statut (Program.cs).
- R5 blind-hunter — Réactivation ne restaure pas les articles, pas de distinction retrait admin / suspension. — MEDIUM (choix produit non tranché).
- R6 blind-hunter — Utilisateur suspendu actif pendant la fenêtre du JWT ; nouveaux articles publiés ; SignalR ouvert. — MEDIUM : vérifié (Catalog/Chat ne connaissent pas la suspension).
- R7 blind-hunter — Pas d'auteur ni de motif pour les actions admin. — LOW ; REJETÉ : fix = nouvelles colonnes + plomberie (complexité), peu visible.
- R8 blind-hunter — Frontend sans handler MessageDeleted. — LOW : aucune UI de chat participant n'existe dans le frontend ; le commentaire « voient la suppression en direct » parle des clients SignalR. Gardé comme note d'intention (voir F-intent), pas de patch.
- R9 blind-hunter — Garde ModerationResultConsumer plus large que Removed. — FALSE ; REJETÉ : aucun flux ne renvoie un article non PendingReview en modération (seule valeur initiale PendingReview).
- R10 blind-hunter — Boutons destructifs sans confirmation ni état « en cours », réponses obsolètes du filtre. — LOW (double requête, liste incohérente) ; gardé : fix direct.
- R11 blind-hunter — Listes non paginées / tronquées sans avertissement. — LOW ; REJETÉ : volumétrie POC, pagination = complexité.
- R12 blind-hunter — Course check/suppression catégorie. — LOW ; REJETÉ : pas de FK sur CategoryId, fenêtre de quelques ms, fix transactionnel = complexité.
- R13 blind-hunter — Tests manquants (auto-suspension, 404, GET admin messages non-admin, idempotence, panneaux UI). — LOW pour la plupart ; recoupe R27-R33 ; gardé.
- R14 blind-hunter — Statuts dupliqués admin (texte) / public (entier). — LOW ; REJETÉ : divergence future hypothétique, unifier = toucher l'API publique.
- R15 blind-hunter — README Helm ne documente pas apiPrefix ni /api/chat. — LOW ; gardé : fix direct.
- R16 edge-case-hunter — Retrait admin avec commande Pending → Sold. — HIGH (même cause que R3).
- R17 edge-case-hunter — Suspension avec commande Pending → Sold. — HIGH (même cause que R3).
- R18 edge-case-hunter — PUT price sur Removed. — MEDIUM (= R4).
- R19 edge-case-hunter — PublishAsync échoue après SaveChanges ; le retry tombe sur le retour anticipé et ne republie jamais. — MEDIUM : vérifié (AdminEndpoints `if (user.IsSuspended) return Ok`).
- R20 edge-case-hunter — Suspendu garde ses connexions SignalR. — MEDIUM (= R6).
- R21 edge-case-hunter — Broadcast MessageDeleted échoue après save ; retry 204 sans rediffusion. — LOW : SendAsync de groupe in-process échoue rarement ; fix direct, gardé.
- R22 edge-case-hunter — Course suppression catégorie. — LOW ; REJETÉ (= R12).
- R23 edge-case-hunter — Take(500) silencieux. — LOW ; REJETÉ (= R11).
- R24 edge-case-hunter — Réponse obsolète du filtre de statut. — LOW ; gardé (= R10).
- R25 edge-case-hunter — setError(null) efface l'erreur d'une autre action. — LOW ; REJETÉ : rare, fix = état d'erreur par panneau.
- R26 edge-case-hunter — Config ne révoque pas l'admin ; README « Absente = aucun admin » faux. — MEDIUM (= R2).
- R27 verification-gap — Chemin login ApplyTo non testé. — MEDIUM (gap).
- R28 verification-gap — Client admin.ts non testé (204, erreurs, URL/verbes). — MEDIUM (gap).
- R29 verification-gap — Diffusion MessageDeleted non testée. — MEDIUM (gap).
- R30 verification-gap — DELETE /categories non-admin non testé. — MEDIUM (gap).
- R31 verification-gap — Libellé « Retiré » non testé. — MEDIUM (gap).
- R32 verification-gap — Branche ALTER des SchemaUpgrades jamais exécutée en test. — MEDIUM (gap).
- R33 verification-gap (other) — GET /shops/{id} renvoie les articles Removed aux anonymes. — MEDIUM : vérifié (Include(s => s.Articles) sans filtre) ; contenu retiré toujours visible.
- R34 verification-gap (other) — PUT price sur Removed. — MEDIUM (= R4).
- R35 verification-gap (other) — Enregistrement du hosted service UserSuspendedConsumer non testé. — LOW : les factories retirent tous les IHostedService ; gardé, test simple.
- R36 intent-alignment — « Suppression vendeur » implémentée en suspension réversible ; pas de UI participant pour la modération du chat. — MEDIUM (écart d'intention à faire trancher).

## Deduplicated findings

- F1 HIGH — Un paiement en cours remet en vente/vend un article retiré. [OrderEndpoints.cs:139-143, AdminArticleEndpoints.cs, UserSuspendedConsumer.cs] — members R3,R16,R17 — blind-hunter+edge-case-hunter — route: decision_needed
- F2 HIGH — Rôle Admin attribué sans preuve de possession de l'email, et jamais retiré quand la config change. [AdminEndpoints.cs AdminOptions, Program.cs register/login, helm README] — members R1,R2,R26 — blind-hunter+edge-case-hunter — route: decision_needed
- F3 MEDIUM — Articles retirés encore visibles sur la page boutique publique. [Program.cs GET /shops/{id}] — members R33 — route: patch
- F4 MEDIUM — Un article retiré reste modifiable (prix) et notifie les abonnés. [Program.cs PUT price] — members R4,R18,R34 — route: patch
- F5 MEDIUM — Suspension non rejouable si la publication de l'évènement échoue. [AdminEndpoints.cs suspend] — members R19 — route: patch
- F6 MEDIUM — Un compte suspendu agit encore (JWT 15 min, nouveaux articles, SignalR). [AdminEndpoints.cs, Catalog, ChatHub] — members R6,R20 — route: decision_needed
- F7 MEDIUM — « Suppression vendeur » = suspension réversible ; réactivation ne restaure rien. [AdminEndpoints.cs, UserSuspendedConsumer.cs] — members R5,R36 — route: decision_needed
- F8 MEDIUM — Trous de tests : login ApplyTo, client admin.ts, MessageDeleted, DELETE catégorie non-admin, libellé Retiré, SchemaUpgrades, hosted service, cas 404/idempotence. — members R13,R27,R28,R29,R30,R31,R32,R35 — route: patch
- F9 LOW — Back-office : pas de confirmation/état en cours, réponses obsolètes du filtre. [admin/page.tsx] — members R10,R24 — route: patch
- F10 LOW — Retry de suppression de message sans rediffusion. [AdminChatEndpoints.cs] — members R21 — route: patch
- F11 LOW — README Helm : apiPrefix et route /api/chat non documentés. — members R15 — route: patch

## Rejected
R7, R9 (false), R11, R12, R14, R22, R23, R25 — raisons ci-dessus. R8 rattaché à F7 (note d'intention : aucune UI participant du chat n'existe).

## Décisions de l'utilisateur (2026-12-04)

- F1 → expirer la session Stripe des commandes en attente au retrait / à la suspension ; garde-fou webhook (article retiré reste retiré, warning pour remboursement manuel). Appliqué.
- F2 → rôle Admin réservé aux emails confirmés et recalculé depuis `Admin:Emails` à chaque connexion / refresh. Appliqué.
- F6 → limite connue, documentée (README, « Limites connues »).
- F7 → suspension réversible sans restauration des articles ; message UI explicite. Appliqué.

## Patches appliqués

F3 (articles retirés masqués sur la page boutique), F4 (prix d'un article retiré non modifiable), F5 (suspension rejouable), F8 (tests : login admin, client admin.ts, diffusion MessageDeleted, DELETE catégorie non-admin, libellé Retiré, SchemaUpgrades Chat/Identity, 404, idempotence ; l'enregistrement du hosted service reste non testé, même situation que les consumers existants), F9 (confirmation, boutons désactivés, réponses obsolètes ignorées), F10 (rediffusion de la suppression), F11 (README Helm apiPrefix).
