# Backlog du POC

Phase 2 des consignes, critère 3 de la grille : exigences reformulées en user stories avec critères d'acceptation.
Chaque critère cite le test qui le prouve, ou dit qu'il n'est pas couvert. Les tests tournent en CI
(`.github/workflows/pipeline.yml`).

**Priorités (MoSCoW)** : **M** indispensable, **S** important, **C** optionnel.
**États** : fait, partiel, à faire.

## Fonctionnalité retenue : publier un article avec contrôle automatisé

> Le contexte demande un contrôle de chaque article avant sa mise en ligne, automatisé autant que possible.
> Un article soumis n'est donc jamais visible avant un verdict, rendu sans intervention humaine.

### US1. Soumettre un article (M, fait)

**En tant que** vendeur, **je veux** soumettre un article **afin de** le vendre.

| Critère d'acceptation | Preuve |
|---|---|
| Étant donné un vendeur, quand il soumet un article, alors l'article est en attente de contrôle et absent du catalogue public | `Creating_an_article_publishes_ArticleSubmittedEvent_and_keeps_it_out_of_the_public_catalog` |
| Un vendeur ne peut pas publier dans la boutique d'un autre | `A_seller_cannot_publish_an_article_in_another_sellers_shop` |
| Une catégorie inconnue est refusée | `Creating_an_article_with_an_unknown_category_is_rejected` |
| Un article porte de une à cinq photos, affichées dans l'ordre d'envoi | `Submitted_photos_are_listed_in_order_and_served_with_their_real_type` |
| Les photos d'un article en attente, refusé ou retiré ne sont pas servies | `Photos_of_an_article_that_is_not_approved_are_not_served` |
| Un article sans photo est refusé | `An_article_without_a_photo_is_refused_by_the_api` |
| Un fichier qui n'est pas une image JPEG, PNG ou WebP est refusé | `Content_that_is_not_a_supported_image_is_rejected` |
| Les photos sont réduites et perdent leur position GPS avant l'envoi | `réduit une grande photo à 1600 px en gardant ses proportions` et `n'envoie que l'image réencodée, jamais le fichier d'origine` (Jest) |

### US2. Contrôler l'article automatiquement (M, fait)

**En tant que** responsable de la plateforme, **je veux** que chaque article soit contrôlé sans intervention
humaine **afin de** n'afficher que des articles conformes.

| Critère d'acceptation | Preuve |
|---|---|
| Un article conforme est approuvé, la décision est conservée et le résultat est publié | `Submitted_article_is_approved_persisted_and_result_published` |
| Un prix nul est refusé | `An_article_with_a_zero_price_is_rejected` |
| Un champ vide, trop long, ou un prix hors limites (0,01 € à 50 000 €) est signalé dans le formulaire et refusé par l'API | `vente.test.tsx`, `A_bad_new_article_is_refused_and_not_saved` |
| Un texte douteux est laissé à un administrateur | `A_doubtful_text_is_left_to_an_administrator` |
| Un email, un téléphone ou un lien dans l'annonce est refusé | `Contact_details_or_a_link_are_rejected` |
| Une description de moins de 10 caractères est refusée | `An_article_with_a_too_short_description_is_rejected` |
| Une photo choquante est refusée, une photo incertaine est laissée à un administrateur | `The_worst_photo_decides` |
| Un article dont les photos ne peuvent pas être analysées ne va jamais en ligne seul | `An_article_whose_photos_cannot_be_checked_never_goes_online_by_itself` |
| L'administrateur décide des cas douteux, photos à l'appui | `Only_an_admin_sees_a_doubtful_article_and_its_photo`, `An_admin_puts_a_doubtful_article_online_once` |
| Une contrefaçon est reconnue sur la photo | **Non couvert** : seuls les mots du texte sont vérifiés ([ADR 0037](adr/0037-moderation-automatique-photos.md)) |
| Un article sans titre est refusé | `An_article_without_a_title_is_rejected` |
| Un contrôle qui échoue cinq fois est abandonné, sans boucle infinie | `HandleDeliveryAsync_abandons_the_message_after_MaxAttempts_instead_of_looping_forever` et scénario S4 de l'[expérimentation](experimentation.md) |

### US3. Connaître le verdict (M, fait)

**En tant que** vendeur, **je veux** voir si mon article est en ligne ou refusé, et pourquoi, **afin de** le corriger.

| Critère d'acceptation | Preuve |
|---|---|
| Un article approuvé passe en ligne | `Approved_result_publishes_the_article_and_emits_event` |
| Un article refusé garde son motif | `Rejected_result_marks_the_article_rejected_with_reason` |
| Le motif est affiché sur la page de l'article | `affiche le motif de rejet` (Jest) |
| Un verdict tardif ne remet pas en ligne un article retiré | `A_late_moderation_verdict_does_not_republish_a_removed_article` |

### US4. Être prévenu d'un article intéressant (M, fait)

**En tant qu'** acheteur, **je veux** être notifié quand un article correspond à mes centres d'intérêt
**afin de** ne pas le manquer.

| Critère d'acceptation | Preuve |
|---|---|
| De bout en bout, un article conforme est publié et l'acheteur abonné est notifié | `Article_conforme_est_publie_et_notifie_l_acheteur_abonne` (acceptation) |
| De bout en bout, un article suspect est refusé et personne n'est notifié | `Article_suspect_est_rejete_sans_notifier_l_abonne` (acceptation) |
| Un acheteur dont le mot-clé ne correspond pas n'est pas notifié | `Matching_subscription_gets_a_notification_and_others_do_not` |
| Un acheteur ne lit pas les notifications d'un autre | `Reading_another_users_notifications_is_forbidden` |

## Autres stories du POC

| Story | Priorité | État | Critères principaux et preuves |
|---|---|---|---|
| **US5.** En tant qu'acheteur, je veux payer sur la plateforme afin d'acheter sans transmettre ma carte au vendeur | M | fait | Commission de 5 % gardée, vendeur payé après la réception, sans les frais de port : `The_seller_is_paid_the_price_minus_the_commission_once_the_buyer_confirms_the_reception`. Paiement signé : `A_signed_payment_webhook_marks_the_order_paid_sells_the_article_and_publishes_OrderPaidEvent`. Falsification refusée : `A_webhook_with_an_invalid_signature_is_rejected_and_changes_nothing` |
| **US6.** En tant que responsable de la plateforme, je veux masquer emails et téléphones dans le chat afin d'éviter les paiements hors plateforme | M | fait | `Sanitize_masks_email_addresses`, `Sanitize_masks_french_phone_numbers`, `Email_addresses_and_phone_numbers_are_masked` |
| **US10.** En tant qu'acheteur, je veux écrire au vendeur d'un article afin de lui poser une question avant d'acheter | S | fait | `Buyer_and_seller_exchange_messages_about_an_article`, `A_third_party_can_neither_read_nor_write_in_a_conversation`, `Messages_reach_the_other_participant_live_and_nobody_else` |
| **US7.** En tant qu'acheteur, je veux être prévenu d'un changement de prix ; l'anti-fraude aussi | S | fait | `Updating_the_price_of_an_article_publishes_PriceChangedEvent`, `Large_variations_are_flagged_with_a_reason`, `Message_mentions_whether_the_price_went_up_or_down` |
| **US8.** En tant qu'admin, je veux retirer un article ou suspendre un vendeur hors charte | S | fait | `Admin_removes_a_published_article_which_disappears_from_the_catalog`, `Suspending_a_seller_removes_their_articles_on_sale_but_keeps_sold_ones`, `A_non_admin_cannot_use_the_back_office` |
| **US9.** En tant qu'acheteur, je veux des articles recommandés selon mes centres d'intérêt | C | fait | Rangée « Pour vous » du catalogue : `Recommendations_follow_the_interests_and_skip_my_own_articles`, `montre les articles des centres d'intérêt, et les cache pendant une recherche` (Jest) |
| **US11.** En tant que vendeur, je veux modifier ou retirer mon article | S | fait | `A_new_price_or_parcel_applies_at_once_and_is_announced`, `New_content_goes_back_through_the_control_without_announcing_the_article_twice`, `The_seller_withdraws_an_article_unless_it_is_bought` |
| **US13.** En tant qu'utilisateur, je veux choisir comment je suis prévenu | S | fait | `Each_topic_follows_its_own_choice`, `The_daily_digest_groups_everything_in_one_email_and_is_sent_once`, `An_offer_reaches_the_other_person` |
| **US17.** En tant que direction, je veux pouvoir retrouver les données après une panne | M | fait | Une copie par jour hors du serveur, 31 gardées (DAG `collector_db_backup`) : `The_service_account_can_back_up_and_restore_its_database`, `A_restored_copy_brings_back_the_data_of_that_moment_photos_included`, `A_copy_that_is_incomplete_or_from_another_service_changes_nothing` |

## PMV2 : les lots suivants

Le PMV1 permet de vendre et d'acheter de bout en bout. Le PMV2 est découpé en trois lots, dans cet ordre. Le lot 1 est la
condition pour ouvrir au public. Les tailles (petite, moyenne, grande) sont des estimations, à affiner avec l'équipe.

### Lot 1 : confiance (M)

| Story | Critères d'acceptation | Services | Taille |
|---|---|---|---|
| **US15.** En tant qu'acheteur, je veux signaler un problème sur un colis et être remboursé | Un litige ouvert bloque le versement au vendeur ; un remboursement accepté rend l'argent sur la carte et prévient les deux personnes | Catalog, Notification, Stripe | Grande |
| **US16.** En tant qu'utilisateur, je veux que personne ne puisse voler ma session | Aucun jeton lisible par un script de la page ; un script injecté est refusé par le navigateur (L4, L9 et L10 du [plan de remédiation](plan-remediation.md)) | Identity, site, tous les services | Grande |
| **US18.** En tant que vendeur, je veux qu'aucune action ne soit perdue si la messagerie est arrêtée | Un événement publié pendant l'arrêt de RabbitMQ est livré au redémarrage, une seule fois (L2) | Catalog, Identity, Moderation | Moyenne |

### Lot 2 : fidélisation (S)

| Story | Critères d'acceptation | Services | Taille |
|---|---|---|---|
| **US12.** En tant qu'acheteur, je veux garder des articles en favoris | Un article ajouté se retrouve sur tous mes appareils ; une baisse de prix me prévient si je l'ai choisi | Catalog, Notification, site | Petite |
| **US19.** En tant qu'acheteur, je veux des recommandations selon ce que je regarde | Les articles proposés suivent les catégories vues ; je peux refuser ce suivi et l'effacer. Demandé par la direction pour la V2 | Nouveau service, Catalog | Moyenne |
| **US20.** En tant que vendeur, je veux plusieurs boutiques | Chaque article appartient à une seule de mes boutiques ; le modèle de données le permet déjà ([ADR 0033](adr/0033-articles-sans-boutique.md)) | Catalog, site | Petite |

### Lot 3 : croissance (C)

| Story | Critères d'acceptation | Services | Taille |
|---|---|---|---|
| **US21.** En tant que vendeur, je veux vendre un objet rare aux enchères | Une offre est refusée si elle est trop basse ou arrive après la fin ; le gagnant reçoit la demande de paiement | Nouveau service, Catalog | Grande |
| **US22.** En tant que direction, je veux suivre les ventes et les commissions | Ventes, commissions et catégories par période, sans aucune donnée personnelle | Catalog, Airflow | Moyenne |
| **US14.** En tant que direction, je veux diffuser des publicités ciblées sur des sites partenaires | Aucun suivi avant l'accord du visiteur ; l'accord se retire en un clic | Nouveau service, site | Moyenne |

### Plus tard

Vente en direct vidéo pendant des événements, assistant avant-vente, détection des contrefaçons sur les photos.
Ces idées viennent du contexte ; elles attendent les retours du PMV2.

## Exigences transverses

| Exigence | Critère vérifiable | Preuve |
|---|---|---|
| Accessibilité | Aucune violation axe-core `serious` ou `critical` sur les 7 pages principales | `accessibilite.test.tsx` |
| Sécurité | Aucune vulnérabilité High ou Critical connue | Jobs `vulnerabilities` et `scan-images` |
| Résilience | Aucun événement perdu si un consumer s'arrête ou si le broker redémarre | Scénarios S2 et S3 de l'[expérimentation](experimentation.md) |
| Performance | p95 < 500 ms sur le catalogue à 50 utilisateurs, moins de 1 % d'erreurs | 468 ms, 0 erreur le 2027-01-01 (194 ms avant le réglage du CPU) (`load-tests/demo.sh`) |
| Internationalisation | Site en français et en anglais, chaque texte du site traduit ([ADR 0036](adr/0036-site-en-francais-et-en-anglais.md)) | `chaque texte du site a sa traduction anglaise` (`i18n.test.tsx`) |
