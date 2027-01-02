# Collector.shop : Bloc "Superviser et assurer le développement des applications logicielles"

> README de pilotage de projet. Il centralise les consignes, le contexte métier, les décisions
> d'architecture déjà actées, et surtout les **questions encore ouvertes**. À relire/mettre à jour
> à chaque session de travail : c'est la source de vérité pour tous les prompts futurs sur ce repo.

- **Évaluation** : Bloc individuel *Superviser et assurer le développement des applications logicielles* (CESI, INFMAALSIA2V)
- **Rôle joué** : Lead Developer chez Collector (start-up fictive)
- **Format de rendu** : Soutenance orale 20 min + 15 min d'échange, devant un public "spécialiste du développement" (pas de vulgarisation)
- **Échéance cible** : soutenance en **janvier 2027** (jour exact non fixé, voir [Questions ouvertes](#questions-ouvertes))
- **Documents sources** (à la racine du repo, ne pas modifier) :
  - `Consignes eval bloc Superviser et Assurer Développment.pdf`
  - `contexte_Collector.pdf`
  - `Grille_eval_bloc_INFMAALSIA2V_Superviser_dev_apps_logicielles.xlsx`

---

## 1. Contexte métier (résumé)

**Collector** est une start-up française (5 ans d'existence), historiquement événementielle (salons
d'objets de collection "du quotidien" : baskets éditions limitées, posters dédicacés, figurines,
cassettes V2000...), qui vient de lever des fonds en crowdfunding pour lancer **Collector.shop**,
une marketplace web de vente d'objets de collection **entre particuliers**.

- Commission de **5 %** prélevée par Collector sur chaque transaction.
- Équipe IT toute récente : 1 Lead Dev (= moi dans l'exercice), 2 dev confirmé·e·s (5 ans d'XP).
  Embauches futures possibles, pas de contrainte budget/RH dans l'exercice (mais rester réaliste,
  pas de "mouton à 5 pattes").
- SI existant limité : Office 365 Business Standard, Power BI, Exchange, Adobe CC, laptops Windows 11,
  1 Mac (design), site vitrine WordPress hébergé en France. **Rien d'existant côté app** : tout est à
  construire.

### Rôles utilisateurs

| Rôle | Capacités |
|---|---|
| **Visiteur** (non authentifié) | Parcours du catalogue uniquement |
| **Acheteur** | Inscription obligatoire pour acheter. Espace dédié (achats en cours, historique, notifications, chat). Recommandations selon centres d'intérêt paramétrables. |
| **Vendeur** | Inscription obligatoire pour vendre. Peut aussi être acheteur. Publie directement ses articles (le sujet permet plusieurs boutiques virtuelles ; le site n'en montre pas, [ADR 0033](docs/adr/0033-articles-sans-boutique.md)), est affiché comme vendeur particulier. Espace dédié (ventes en cours, historique, notifications, chat). |
| **Admin** | Back-office : gestion des catégories (lui seul peut en créer), suppression d'articles/vendeurs hors charte, modération du chat. |

### Règles métier clés

- Chat acheteur ↔ vendeur accessible depuis les espaces dédiés ; modération possible par l'admin.
- Paiement **uniquement via la plateforme** (carte bancaire pour la v1) : les échanges d'infos
  personnelles (email, téléphone) entre acheteur/vendeur doivent être **techniquement empêchés**
  (anti-contournement du paiement).
- Chaque article : photos + description + prix + frais de port (automatiques selon la taille du colis choisie
  par le vendeur, tarifs dans `ParcelSize.cs`). **Contrôle avant mise en ligne**,
  à automatiser au maximum (le moins d'intervention humaine possible).
- Changement de prix → (1) notifier les acheteurs intéressés, (2) notifier un composant back-office
  anti-fraude.
- La direction veut pouvoir **brancher** un outil de détection de fraude/anomalie (prix suspect,
  vendeur suspect), build vs buy non tranché, l'architecture doit juste le permettre.
- Notifications : nouvel article, article correspondant à un centre d'intérêt, paramétrables,
  visibles dans l'espace perso + envoyées par email.
- Contraintes transverses : **internationalisation**, **accessibilité**, **sécurité de premier plan**
  (transactions financières), **architecture évolutive** (facilité d'ajout de features : enchères,
  live shopping, bot avant-vente, analytics direction...).
- Le sujet est fictif : on peut enrichir/ajouter des exigences tant que c'est cohérent avec le métier.

---

## 2. Travail demandé (consignes officielles)

La mission se déroule en **3 phases**, toutes à restituer en soutenance :

1. **Structuration du processus de développement**
   - 4 indicateurs/métriques de qualité logicielle (appui possible sur **ISO 25010**), avec
     justification de leur rôle anti-dette-technique.
   - Cycle de vie du développement intégrant une démarche **DevSecOps** (mesures de sécurité par
     étape clé), schéma détaillé du pipeline **CI/CD**, tests automatisés intégrés (types + outils),
     lien explicite entre ces outils et les indicateurs qualité.
   - Cartographie des compétences nécessaires au projet + proposition d'une action de formation
     réaliste.
2. **Développement et déploiement (réalisation du POC)**
   - Reformulation des exigences fonctionnelles de **la** fonctionnalité métier retenue, sous forme
     de **backlog** (user stories + critères d'acceptation).
   - Schéma d'architecture technique (sécurité incluse : BDD, protocole de comm, framework...).
   - **Expérimentation** documentée d'une techno/plateforme critique (pas un simple test de langage
     ou de communication front/back), protocole, environnement de test, étapes de reproduction,
     difficultés, limites, résultats justifiant l'adoption (ou le rejet).
   - Développement du prototype : au moins **une fonctionnalité métier** fonctionnelle, démontrée par
     tests d'appel/acceptation (réutilisables comme 2 des tests minimum du pipeline CI/CD). Respect
     de l'architecture définie, intégration d'une solution de sécurité (HTTPS/TLS, auth/autorisation,
     scan de vulnérabilités), d'une composante d'observabilité (logs centralisés, métriques ou
     tracing), pipeline CI/CD avec **au minimum 2 types de tests**.
   - Démonstration en soutenance de la **montée en charge** (Siege/JMeter ou équivalent), pas
     obligatoirement dans le pipeline CI/CD.
3. **Plan de remédiation (analyse sécurité)**
   - Analyse des résultats de tests et métriques collectées (dont les tests de charge).
   - Identification des vulnérabilités potentielles.
   - Plan de remédiation priorisé et justifié, adapté au contexte Collector.

### Conseils pris en compte
- Vocabulaire précis exigé (pas d'approximation côté jury technique).
- Schémas lisibles et complets (pas de notation sur la forme "PowerPoint").
- Démo du prototype à préparer pour éviter l'effet démo raté → prévoir une **vidéo de secours**.

---

## 3. Grille d'évaluation (10 critères, barème A/B/C/D)

Chaque critère est noté 5/4/2/1 pt. Moyenne convertie en lettre : **A ≥ 4,6**, **B ≥ 3,6**, **C ≥ 1,6**, **D < 1,6**.

| # | Critère | Ce qui est attendu pour le niveau max (5 pts) |
|---|---|---|
| 1 | Fiabilité du protocole d'expérimentation | Protocole complet (techs, interactions), difficultés + résultats présentés, justifie l'adoption |
| 2 | Qualité technique du prototype | POC valide les points clés d'architecture (découpage, comm. inter-services, sécurité, hébergement, orchestration), bien documenté |
| 3 | Démonstration de fonctionnalité métier | La feature répond au besoin exprimé par la MOA |
| 4 | Conformité du processus CI/CD | Pipeline schématisé + conforme, POC intègre la plateforme CI/CD en cohérence avec le schéma |
| 5 | Environnement d'exécution / déploiement | POC exécuté dans un **environnement managé**, disponibilité + montée en charge démontrées |
| 6 | Indicateurs de qualité logicielle | ≥ 4 indicateurs, servent des objectifs qualité, mesurés, mettent en évidence des axes anti-dette-technique |
| 7 | Conformité du processus de test | Process formalisé (types, outils, parties prenantes), ≥ 2 types de tests appliqués et **réussis** |
| 8 | Remédiation sécurité | Plan priorisé sur les risques critiques, ≥ 2 bonnes pratiques de sécu **intégrées au POC** |
| 9 | Gestion des compétences équipe | Compétences recensées, expertises à acquérir identifiées, ≥ 1 action de formation concrète |
| 10 | Qualité de la présentation | Schémas lisibles, démo préparée, discours fluide/structuré, vocabulaire précis |

**Point d'attention critère 5** : il faut un **environnement managé** (pas juste "ça tourne en local
sur mon poste") → conforte le choix K3s sur un serveur distant plutôt qu'un simple `docker-compose` local.

**Point d'attention critère 8** : au minimum 2 bonnes pratiques de sécurité doivent être **dans le
POC lui-même**, pas seulement sur le papier (ex: HTTPS/TLS + JWT, ou JWT + scan de vulnérabilités).

---

## 4. Décisions d'architecture actées

Détail de chaque décision : [docs/adr/](docs/adr/README.md).

> Journal daté. Toute décision ici a été validée explicitement par l'utilisateur. Ne pas la remettre
> en cause sans repasser par une question.

| Sujet | Décision | Date | Justification |
|---|---|---|---|
| Langage backend | **C# / .NET uniquement**, microservices | 2026-10-11 | Confort du dev, cohérence stack, pas de dispersion polyglotte finalement (Python envisagé puis écarté) |
| Frontend | **Next.js (React)**, SPA assez complet | 2026-10-11 | Demandé explicitement, parcours complet démontrable en soutenance |
| Base de données | **SQL Server uniquement**, **une instance par environnement**, avec une base et un utilisateur limité par service ([ADR 0032](docs/adr/0032-sql-server-unique-par-environnement.md)) | 2026-12-27 | Remplace « une instance par service » (2026-10-11) : quinze instances étaient démesurées pour un seul serveur. Un service ne lit toujours pas la base d'un autre, les droits SQL l'en empêchent |
| Vente | **Des articles, pas de boutique à l'écran** ; `Shop` reste un rangement interne ([ADR 0033](docs/adr/0033-articles-sans-boutique.md)) | 2026-12-31 | Demande utilisateur ; le sujet dit qu'un vendeur « peut » créer des boutiques. |
| Données personnelles | **Copie et suppression par la personne elle-même** ([ADR 0034](docs/adr/0034-donnees-personnelles.md)) | 2026-12-31 | RGPD ; chaque service efface ses propres données. |
| Commission | **5 % du prix de l'article, sans les frais de port** | 2026-12-31 | Demande utilisateur ; les frais de port paient le colis. |
| Notes | **De 1 à 5, sans commentaire**, entre acheteur et vendeur après réception | 2026-12-31 | Exigence du sujet ; un texte libre demanderait une modération et permettrait d'échanger des coordonnées. |
| Suivi de colis | **Numéro simulé** (`Order.TrackingNumber`), sans transporteur | 2026-12-31 | Hors sujet, utile à la démonstration. |
| Offres de prix | **Dans la conversation** : l'acheteur propose, le vendeur accepte, refuse ou propose un autre prix. Un prix accepté ne vaut que pour cet acheteur et ne réserve pas l'article | 2027-01-01 | Demande utilisateur. Le prix reste décidé par Catalog, Chat ne fait que l'afficher. |
| Tout effacer | **Bouton du back-office, dev seulement** (`dataReset` dans les valeurs Helm, `DataReset__Enabled`). Les comptes admin restent | 2027-01-01 | Demande utilisateur. Ailleurs, l'endpoint répond 404 et aucun service n'écoute l'évènement. |
| Modifier ou retirer un article | Le vendeur change le prix ou le colis tout de suite ; **un texte ou des photos modifiés repassent par le contrôle automatique**. Impossible une fois l'article acheté | 2027-01-01 | Demande utilisateur. Sinon, il suffirait de publier une annonce correcte puis de la changer. |
| Recommandations | **Rangée « Pour vous »** du catalogue, d'après les centres d'intérêt (mots-clés) gardés par Notification | 2027-01-01 | Demandé par le sujet. Le site transmet les mots-clés à Catalog : aucun service ne lit la base d'un autre. |
| Favoris, publicité ciblée | **Reportés au PMV2** | 2027-01-01 | Utiles mais pas indispensables au PMV1. La publicité sur des sites partenaires est citée par le contexte, pas par la grille. |
| Notifications | Par sujet (centres d'intérêt, offres de prix) : **sur le site ou non, et email tout de suite, un résumé par jour ou jamais**. Commandes et sécurité du compte : toujours | 2027-01-01 | Demande utilisateur et du sujet. Le résumé part d'Airflow (`collector_send_notification_digests`), pas d'un scheduler dans le service. |
| Langues | **Site en français et en anglais** : bouton dans la barre du haut, sinon langue du navigateur ([ADR 0036](docs/adr/0036-site-en-francais-et-en-anglais.md)) | 2027-01-01 | Exigence du contexte (internationalisation). Remplace le choix « français uniquement » du 2026-12-05. Emails et textes des vendeurs restent en français. |
| Mot de passe oublié | **Lien de 15 min par email**, purge quotidienne par Airflow ([ADR 0035](docs/adr/0035-mot-de-passe-oublie.md)) | 2026-12-31 | Demande utilisateur. |
| Authentification | **JWT maison** (pas Keycloak) | 2026-10-11 | Choix utilisateur, à documenter comme solution de sécurité minimale (critère grille #8) |
| Contrôle des articles | **Automatique, photos comprises** ; un administrateur ne décide que des cas douteux ([ADR 0037](docs/adr/0037-moderation-automatique-photos.md)) | 2027-01-02 | Demande utilisateur, et exigence du sujet : « automatisé le plus possible ». |
| Message broker | **RabbitMQ** | 2026-10-11 | Sert de "techno d'expérimentation" documentée (phase 1.2.2), events : article publié, prix changé, alerte fraude |
| CI/CD | **GitHub + GitHub Actions** | 2026-10-11 | Intégration simple, registre d'images GHCR, Dependabot/CodeQL dispo |
| Qualité de code | **SonarQube auto-hébergé** (serveur déjà existant côté utilisateur) | 2026-10-11 | Déjà en place, pas de nouvel outil à opérer |
| Orchestration | **K3s sur un serveur dédié au projet** : OVH à l'origine, VPS Hostinger depuis le 2026-12-30 | 2026-10-11 | Remplit l'exigence "environnement managé" du critère #5 |
| Entrée réseau / Gateway | **Traefik** (fourni nativement par k3s), **pas de gateway applicatif custom** (YARP abandonné) | 2026-10-11 | Traefik déjà présent sur le serveur OVH, routage HTTP/HTTPS direct vers chaque service K8s (IngressRoute), chaque service valide son propre JWT. Moins de code à maintenir pour un solo dev |
| Environnements | **3 environnements : dev, uat, prod**, chacun un namespace K8s dédié (`collector-dev`, `collector-uat`, `collector-prod`) | 2026-10-11 | Un seul chart Helm, une valeur par environnement, déployable sans changement de template |
| Secrets | **Infisical**, synchronisé vers K8s via l'Infisical Secrets Operator | 2026-10-11 | Demandé explicitement par l'utilisateur |
| Version .NET | **.NET 10 (LTS)** | 2026-10-11 | Dernière LTS disponible à la date du projet |
| Observabilité (logs) | **Omnia** (outil propriétaire de l'utilisateur, omnia-monitoring.com) : exceptions non gérées, connexions, alertes Grafana, et logs `ILogger` >= Warning (file bornée + plafond 60/min, 2026-12-04) | 2026-10-11 | Outil déjà opéré par l'utilisateur ; le plafond évite de rejouer l'incident de flot de logs du 2026-10-24 |
| Observabilité (métriques) | **Prometheus + Grafana**, en complément d'Omnia si besoin | 2026-10-11 | Standard K8s, dashboards de charge utiles en soutenance |
| Load testing | **k6** (scénario versionné dans `load-tests/`) | 2026-10-19 | Scriptable en JS, seuils qui font échouer le run (réutilisable en gate), ~50 Mo de RAM ; équivalent accepté par les consignes (« Siege/JMeter ou équivalent ») |
| Stratégie de branches | **`develop`→dev, `uat`→uat, `master`→prod** (push direct, pas de tags), déploiement prod protégé par l'environnement GitHub "production" (reviewer requis) | 2026-10-14 | Le repo utilise `master` comme branche par défaut (pas `main`), alignement du pipeline CD sur les branches réelles, schéma tag-based abandonné pour rester simple en solo dev |
| Stratégie de branches (révisée) | **`develop`→dev, `master`→uat, release (tag) publiée depuis master→prod** : remplace la ligne ci-dessus, branche `uat` dédiée abandonnée | 2026-10-20 | `develop`/`uat`/`master` ne divergeaient jamais vraiment en contenu : les garder synchronisées demandait un fast-forward manuel à chaque fois (observé en session). Une release versionnée (tag) est un geste de promotion en prod plus explicite et plus sûr qu'un simple 3e push ; `deploy-prod` ne rebuild pas, il réutilise par son SHA l'image déjà buildée/poussée lors du push sur master qui a précédé la release : ce qui tourne en prod est donc exactement ce qui a été validé en uat |
| Nom de domaine | **romainmurier.com** : `dev.collector.romainmurier.com` (dev), `uat.collector.romainmurier.com` (uat), `collector.romainmurier.com` (prod) | 2026-10-14 | Domaine personnel de l'utilisateur, déjà configurable (DNS + cert-manager/Let's Encrypt) |
| Séparation des secrets | **GitHub** (secrets de **repo**, une seule valeur de chaque) = secrets d'infra CI/CD : `KUBE_CONFIG_B64`, `INFISICAL_CLIENT_ID`/`INFISICAL_CLIENT_SECRET`, `SONAR_HOST_URL`/`SONAR_TOKEN`. **Infisical** = secrets applicatifs uniquement, jamais lus par la CI, synchronisés en continu vers K8s par l'Infisical Secrets Operator (`resyncInterval: 60`), dont le Secret d'auth (`infisical-machine-identity`) est lui-même reprovisionné à chaque déploiement via `--set` depuis les GitHub Secrets ci-dessus | 2026-10-15 | Les 3 environnements tournent sur le **même cluster OVH physique** : ce sont des valeurs identiques pour dev/uat/prod, donc secret de repo (pas de secret d'environnement : le job `deploy-prod` est déjà bloqué par l'approbation reviewer via `environment: production`, dupliquer la valeur n'ajoutait aucune barrière réelle en plus). Objectif annexe : changer de serveur (nouveau `KUBE_CONFIG_B64`) ne doit demander aucune étape manuelle côté Infisical, satisfait en faisant provisionner `infisical-machine-identity` par le chart lui-même |
| Mot de passe SQL Server par service | `MSSQL_PASSWORD__<service>` : un utilisateur `collector_<service>` par service ; `MSSQL_SA_PASSWORD` réservé à l'initialisation. Chaque pod ne reçoit que ses propres secrets | 2026-12-27 | Remplace « un `sa` par service » (2026-10-16) : plus aucun service n'est administrateur de SQL Server |
| Paiement | **Tout se passe sur le site** (Stripe en mode test, invisible) : champs carte dans la page de commande, identité et RIB du vendeur saisis dans « Portefeuille » et envoyés à Stripe sous forme de jetons. Collector encaisse, garde **5 %** (sur l'article seul, voir « Commission », montant **figé et persisté** dans `Order.CommissionAmount`) et les **frais de port**. Quand l'acheteur confirme la réception, le prix de l'article moins la commission va dans le **portefeuille** du vendeur, qui le vire vers son RIB quand il veut. Le vendeur n'a aucun accès à Stripe ; un vendeur dont le compte n'est pas prêt ne peut pas vendre. Code derrière `IPaymentGateway` (ADR 0021) | 2026-10-20, révisé le 2026-12-31 | Aucune donnée de carte ni bancaire chez Collector (périmètre PCI minimal), commission réellement prélevée même en démo, personne ne quitte le site (exigences utilisateur) |
| Traitements récurrents | **Airflow existant** de l'utilisateur (aucune nouvelle instance) : endpoints `/internal/*` protégés par `X-Maintenance-Key` (404 si clé absente) appelés par 7 DAGs au 2027-01-02 ([liste](infra/airflow/README.md)), pas de scheduler dans les services. Convention des dépôts `{app}-airflow` : fichiers à plat préfixés `collector_`, un fichier par DAG. dev **et** uat partagent l'instance dev (`/opt/airflow-dev`), une tâche par environnement (`expand`), prod sur `/opt/airflow-prod` | 2026-10-20 | Un seul fichier par DAG pour 2 environnements, aucune collision avec omnia/porty (préfixe), l'instance dev ne peut pas atteindre la prod |
| Stack de monitoring | **Prometheus + kube-state-metrics + Grafana + Headlamp**, un chart par dossier (`infra/prometheus`, `infra/kube-state-metrics`, `infra/grafana`, `infra/headlamp`), un seul namespace `collector-monitoring` pour les 3 environnements. **Pas d'ArgoCD** (le pipeline fait déjà `helm upgrade`), pas de Loki (logs = Omnia), pas d'Alertmanager. Mot de passe admin Grafana dans Infisical (`/monitoring`). Headlamp en lecture seule (jeton `view`) | 2026-10-20 | RAM limitée sur un serveur unique ; voir les pods se créer pendant les tests de charge sans outil GitOps |
| Déploiements annexes | Monitoring (`deploy-prometheus`, `deploy-kube-state-metrics`, `deploy-headlamp`, `deploy-grafana` : un job par chart) et DAGs Airflow (`deploy-airflow`) se déploient **en parallèle** de `deploy-dev/uat/prod` et entre eux, avec les mêmes conditions : `needs: build-and-push`, mêmes branches, mêmes environnements GitHub (approbation « production » sur master) | 2026-10-20 | « Mis à jour à chaque push comme l'application » (exigence utilisateur) ; scindé en 4 jobs (un seul job monitoring jugé trop gros) |
| Interface de test de charge | **Serveur local Node sans dépendance** (`load-tests/ui`) : k6 sur 1 à N environnements en parallèle, logs en direct, panneau pods/HPA via kubectl, envoi des métriques k6 vers Prometheus (remote-write via port-forward) | 2026-10-20 | Démo configurable sans ligne de commande ; prod plafonnée et confirmée |
| Licence SQL Server en prod | **Édition Developer conservée partout**, pas de bascule vers une licence Standard/Enterprise ni une offre managée | 2026-10-24 | Évaluation académique (POC), pas une vraie mise en production commerciale, risque de licence accepté explicitement, hors périmètre de l'exercice |
| CORS frontend uat/prod | **Non traité** : seule l'origine dev locale (`http://localhost:3000`, `appsettings.Development.json`) est câblée ; `Cors__FrontendOrigin` du ConfigMap pointe déjà vers le bon domaine par environnement (voir section 4 "Nom de domaine") donc le gap n'est que dans les fichiers `appsettings.Development.json`, pas en K8s | 2026-10-24 | Accepté comme limite connue, pas bloquant pour la soutenance (les 3 environnements K8s ont déjà la bonne valeur via le ConfigMap) |
| Email transactionnel | **SMTP OVH** (`Smtp__Host/Port/User/Password/From` dans Infisical), `SmtpEmailSender` dans Notification.Api. Email résolu via un nouvel endpoint interne `GET /internal/users/{id}/email` sur Identity.Api (même mécanisme `X-Maintenance-Key` que les endpoints Airflow). Secret absent = retombe sur `LoggingEmailSender` (log uniquement) | 2026-10-24 | SMTP déjà disponible côté hébergeur OVH de l'utilisateur, pas de nouveau fournisseur à intégrer |
| Confirmation d'email | **Flux événementiel** : `/auth/register` (Identity) émet `EmailConfirmationRequestedEvent` (RabbitMQ) après création du jeton (`ConfirmationToken`, même protocole que `RefreshToken`, hash seul persisté, 48h de validité) ; Notification consomme et envoie le lien vers `GET /auth/confirm-email?token=...` (Identity, réponse HTML directe, pas de redirect frontend). `User.IsEmailConfirmed` mis à jour, mais **rien n'est bloqué** pour un compte non confirmé (pas demandé). Purge quotidienne (`collector_purge_confirmation_tokens`, même pattern que `collector_purge_refresh_tokens`) | 2026-10-24 | Mêmes patterns que l'existant (RefreshToken, OrderPaidEvent/Consumer, DAG Airflow) plutôt que d'introduire un nouveau mécanisme |
| Convention de commits | **Conventional Commits en français, avec un scope** (`fix(airflow): …`, `feat(catalog): …`) | 2026-12-04 | Déjà la pratique observée dans l'historique ; formalisée dans `AGENTS.md` pour que les agents la suivent |
| Back-office admin | **Pages `/admin` du frontend existant** (garde de rôle), pas d'application séparée. Admins déclarés par `Admin__Emails` (Infisical), rôle accordé seulement à un email **confirmé** et recalculé à chaque connexion. « Suppression vendeur » = **suspension réversible** : connexion bloquée, articles en vente retirés (statut `Removed`), paiements Stripe en cours expirés ; la réactivation ne remet pas les articles en vente. Articles et messages retirés en suppression douce (historique et commandes conservés) | 2026-12-04 | Décisions prises lors de la revue BMAD : pas de destruction de données liées à des commandes, liste d'admins pilotée par la config sans endpoint d'élévation |

---

## 5. Architecture technique proposée

Découpage **microservices C#**, exposés directement par **Traefik** (fourni nativement par k3s,
pas de gateway applicatif custom à maintenir), communiquant en synchrone (HTTP/REST, DNS K8s natif)
pour les requêtes utilisateur et en asynchrone (RabbitMQ, aussi via DNS K8s) pour les événements
métier. Chaque service possède sa **propre base** et son utilisateur SQL, limité à cette base, sur une instance
SQL Server commune à l'environnement ([ADR 0032](docs/adr/0032-sql-server-unique-par-environnement.md)).

```mermaid
flowchart TB
    U["Navigateur<br/>visiteur, acheteur, vendeur, admin"]
    ST["Stripe<br/>Paiements + Connect"]
    SMTP["SMTP OVH"]
    OM["Omnia<br/>logs centralisés"]
    INF["Infisical<br/>secrets applicatifs"]
    AF["Airflow<br/>tâches planifiées"]

    subgraph K3S["Cluster K3s, un namespace par environnement (NetworkPolicies : tout refusé par défaut)"]
        TR["Traefik<br/>TLS (cert-manager), routage par chemin"]
        FE["Frontend<br/>Next.js"]
        ID["Identity<br/>JWT, comptes, rôles"]
        CS["Catalog & Shop<br/>articles, commandes, commission 5 %"]
        CH["Chat<br/>SignalR"]
        NO["Notification<br/>in-app + email"]
        MO["Moderation / Fraud<br/>règles automatiques"]
        MQ{{"RabbitMQ<br/>exchange topic collector.events"}}
        subgraph SQL["SQL Server, une instance : une base et un utilisateur par service"]
            IDDB[("identity")]
            CSDB[("catalog")]
            CHDB[("chat")]
            NODB[("notification")]
            MODB[("moderation")]
        end
        SEC["Opérateur Infisical<br/>→ Secret K8s"]
    end

    subgraph MON["Namespace collector-monitoring"]
        PR["Prometheus<br/>+ kube-state-metrics"]
        GR["Grafana"]
        HL["Headlamp<br/>lecture seule"]
    end

    U -->|"HTTPS"| TR
    TR --> FE
    TR -->|"/api/identity"| ID
    TR -->|"/api/catalog"| CS
    TR -->|"/hubs/chat, WebSocket"| CH
    TR -->|"/api/notifications"| NO
    ID -->|"TDS 1433"| IDDB
    CS -->|"TDS 1433"| CSDB
    CH -->|"TDS 1433"| CHDB
    NO -->|"TDS 1433"| NODB
    MO -->|"TDS 1433"| MODB
    CS -->|"HTTPS"| ST
    ST -->|"webhook signé HMAC"| TR
    AF -->|"/internal/*, X-Maintenance-Key"| TR
    NO --> SMTP
    INF --> SEC

    ID -.->|"EmailConfirmationRequested, PasswordResetRequested, UserSuspended, UserDeleted"| MQ
    CS -.->|"ArticleSubmitted, ArticlePublished, PriceChanged, OfferChanged, OrderPaid, OrderShipped, OrderReceived"| MQ
    MO -.->|"ArticleModerationResult"| MQ
    MQ -.->|"ArticleSubmitted, PriceChanged"| MO
    MQ -.->|"ArticleModerationResult, UserSuspended"| CS
    MQ -.->|"OfferChanged, OrderPaid, OrderShipped, OrderReceived"| CH
    MQ -.->|"ArticlePublished, PriceChanged, OfferChanged, commandes, emails de compte"| NO

    PR -->|"/metrics, port 9090"| CS
    GR --> PR
    GR -->|"alertes"| OM
    CS -->|"erreurs"| OM
```

- Prometheus lit `/metrics` sur les 5 services .NET et les 5 envoient leurs erreurs à Omnia ; un seul trait
  est dessiné pour chacun, par lisibilité.
- Traits pleins = appels synchrones (Traefik route directement vers le `Service` K8s de chaque
  microservice, pas de passage applicatif intermédiaire).
- Traits pointillés = événements asynchrones via RabbitMQ, atteint lui aussi en DNS K8s natif
  (`collector-rabbitmq`). Moderation n'est pas exposé par Traefik : il communique par RabbitMQ et lit les photos à contrôler auprès de Catalog.

### Services (tous ASP.NET Core / C#)

1. **Identity** (`src/services/Identity/Identity.Api`) : comptes acheteur/vendeur/admin, rôles,
   `POST /auth/register`, `POST /auth/login` (JWT d'accès 15 min + refresh token), `POST /auth/refresh`
   (rotation, détection de rejeu), `POST /auth/logout` (révocation), `POST /auth/session` (403 si le compte est suspendu : le site déconnecte
   alors la personne et affiche pourquoi), `POST /auth/become-seller`. Rate limiting
   sur `/auth/*`. Tout compte est acheteur par défaut, le switch de rôle acheteur ↔ vendeur se fait via
   `become-seller`. `POST /internal/maintenance/purge-refresh-tokens` (clé de maintenance, appelé par Airflow).
2. **Catalog & Shop** (`src/services/Catalog/Catalog.Api`) : articles avec photos (`POST /articles`, `GET /articles/mine`,
   `GET /articles` catalogue public ; la boutique reste un rangement interne, et le site n'appelle plus que `/shops/mine`),
   `GET /articles/{id}/photos/{photoId}`, `GET /parcel-sizes` (frais de port par taille de colis),
   `GET /commission-rate` (le vendeur voit ce qu'il gagne avant de vendre),
   `PUT /articles/{id}/price`, `PUT` et `DELETE /articles/{id}` (modifier, retirer), `GET /articles/recommended` (centres d'intérêt) ; seul le vendeur propriétaire de la boutique peut y publier ou changer un prix),
   publication des événements `ArticleSubmittedEvent` / `ArticlePublishedEvent` / `PriceChangedEvent` /
   `OrderPaidEvent`, consomme `ArticleModerationResultEvent` pour faire passer l'article en ligne.
   **Commandes et paiement** : `POST /orders` (réserve l'article, commission 5 % retenue), `GET /orders/mine`, `GET /orders/sales`,
   `POST /orders/{id}/shipped` (vendeur), `POST /orders/{id}/received` (acheteur, déclenche le versement),
   `GET /articles/{id}/offer`, `POST /articles/{id}/offers`, `POST /offers/{id}/accept`, `POST /offers/{id}/refuse` (offres de prix),
   `GET /orders/{id}`, `GET /orders/{id}/payment` (champs carte), `POST /webhooks/stripe` (signature vérifiée, idempotent). **RIB du vendeur** :
   `PUT` et `GET /seller/payout-account` (jetons Stripe uniquement). **Portefeuille** : `GET /seller/wallet`, `POST /seller/wallet/payouts`. **Maintenance** (Airflow) :
   `POST /internal/maintenance/expire-pending-orders`, `GET /internal/reports/commissions`.
3. **Chat** (`src/services/Chat/Chat.Api`) : une conversation par article et par acheteur (`POST` et `GET /conversations`,
   `GET /conversations/{id}`, `POST .../messages`, `POST .../read`, `GET /conversations/unread-count`), réservée à ses
   deux participants. Le vendeur est demandé à Catalog (`GET /articles/{id}/seller`), jamais au navigateur. `ChatHub`
   SignalR (`/hubs/chat`, JWT via query string `access_token`) pousse les messages en direct ; un seul pod, faute de bus
   SignalR entre pods. Historique persistant, **filtrage automatique email/téléphone** dans les messages
   (anti-contournement du paiement, `PersonalDataFilter`).
4. **Notification** (`src/services/Notification/Notification.Api`) : `POST /subscriptions` (centres
   d'intérêt acheteur), `GET` et `PUT /preferences` (choix de la personne),
   `POST /internal/maintenance/send-digests` (résumé quotidien, appelé par Airflow), consomme `ArticlePublishedEvent` et `PriceChangedEvent`, et prévient
   (sur le site et par email SMTP, selon leurs choix) les acheteurs dont un mot-clé correspond. Consomme aussi `OfferChangedEvent`,
   les événements de commande (payée, envoyée, reçue) et les emails de compte (confirmation, mot de passe oublié).
5. **Moderation/Fraud** (`src/services/Moderation/Moderation.Api`) : consomme `ArticleSubmittedEvent`
   (règles auto. sur le texte et le prix, analyse des photos par un modèle local, ADR 0037) et publie `ArticleModerationResultEvent` ; consomme aussi
   `PriceChangedEvent` pour flaguer les variations de prix suspectes (> 50 %). Trace d'audit persistée
   (`ModerationDecision`) ; la détection passe par l'interface `IFraudDetector` (implémentation par règles
   aujourd'hui) : brancher un outil externe = ajouter une implémentation et changer l'enregistrement DI,
   sans toucher aux consumers (build/buy non tranché par la direction).
6. **Frontend** (`src/frontend/web`) : Next.js (App Router), `output: "standalone"` pour l'image Docker.
   Headers de sécurité (HSTS, CSP en production), renouvellement automatique du jeton d'accès, achat via
   carte sur la page de la commande, pages `/commandes`, RIB du vendeur sur `/portefeuille`.

**Expérimentation** (critère 1) : RabbitMQ sur Kubernetes, protocole et résultats dans
[docs/experimentation.md](docs/experimentation.md), scripts dans `infra/lab`.

**Hors services** (dossier `infra/`) : `helm/collector` (l'application), `prometheus`, `kube-state-metrics`, `grafana`,
`headlamp` (monitoring) et `airflow` (DAGs de maintenance + déploiement vers l'Airflow existant).

**Traefik** n'est pas un service applicatif du repo : c'est l'ingress fourni par K3s
sur le serveur, configuré via les `IngressRoute`/`Middleware` du chart Helm (`infra/helm/collector`).

**Fil rouge "fonctionnalité métier"** (critère grille #3) : *publication d'un article avec contrôle
automatisé avant mise en ligne*, couvre Catalog (soumission), Moderation (règles auto.), Notification
(alerte aux acheteurs intéressés), et traverse RabbitMQ + 3 bases distinctes. Bon
candidat pour la démo car il active plusieurs services en une seule action utilisateur.

### MVP par phases (réalisme solo dev, ~1-2 mois)

- **Phase A (Socle)** : Identity + Catalog/Shop (CRUD boutiques/articles + catalogue) + Frontend
  Next.js (parcours visiteur → inscription → publication article → achat simplifié) + pipeline
  CI/CD de base (build, tests unitaires, SonarQube, image Docker, déploiement dev sur K3s).
- **Phase B (Différenciation)** : RabbitMQ + événements, Chat SignalR, Notification service (mail +
  in-app), déploiement uat sur K3s, observabilité (Omnia + Prometheus/Grafana).
- **Phase C (Sécurité & qualité)** : Moderation/Fraud (règles auto.), scan de vulnérabilités dans le
  pipeline, tests de charge (Siege/JMeter), plan de remédiation, durcissement sécurité (HTTPS/TLS
  partout, policies K8s, secrets via Infisical).

> Objectif : à chaque fin de phase, le POC est démontrable de bout en bout, évite l'écueil "tout est
> à moitié fait" à l'approche de la soutenance.

---

## 6. Stratégie de tests

| Niveau | Outils (C#) | Outils (frontend) | Cible |
|---|---|---|---|
| Unitaire | xUnit + Moq | Jest / React Testing Library | Logique métier isolée (règles commission, règles modération, validation backlog) |
| Intégration | xUnit + `WebApplicationFactory` + Testcontainers (SQL Server) | - | Endpoints API avec vraie base (éphémère) ; RabbitMQ y est remplacé par `FakeEventBus` |
| Acceptation | xUnit (`src/tests/Collector.Acceptance.Tests`, `[Trait("Category", "Acceptance")]`) par HTTP contre les images Docker réelles reliées par RabbitMQ (`docker-compose.acceptance.yml`) | - | Fil rouge article → modération → notification (publication + notification de l'abonné, rejet sans notification), job CI bloquant « Tests d'acceptation » |
| Accessibilité | - | `jest-axe` (axe-core) dans Jest, `src/app/__tests__/accessibilite.test.tsx` | Les 7 pages principales (catalogue, détail article, connexion, inscription, compte, commandes, back-office) rendues avec données simulées : zéro violation serious ou critical, sinon le job « Tests frontend » échoue en nommant la page, la règle et l'élément. `color-contrast` exclue (jsdom ne calcule pas les styles) |
| Charge | k6 (`load-tests/`) | - | Montée en charge du catalogue, hors pipeline |
| Résilience | `infra/lab/broker-experiment.sh` | - | Messagerie : consumer arrêté, broker recréé ou absent ([expérimentation](docs/experimentation.md)), hors pipeline |
| Qualité statique | SonarQube (analyse C#) | SonarQube (analyse JS/TS) | Dette technique, code smells, couverture |
| Sécurité | `dotnet list package --vulnerable`, Trivy (scan image Docker) | `npm audit` | Scan de vulnérabilités (exigence consignes) |

**Parties prenantes** : qui écrit, qui exécute, qui décide.

| Niveau | Écrit par | Exécuté par | Résultat lu par | Décision en cas d'échec |
|---|---|---|---|---|
| Unitaire, intégration | Le développeur de la story | Le développeur, puis la CI | Le développeur et le relecteur | Fusion et déploiement bloqués |
| Acceptation | Le Lead Dev, d'après les critères du [backlog](docs/backlog.md) | La CI | Le Lead Dev et le métier (Product Owner) | Déploiement bloqué ; le métier tranche si le critère est à revoir |
| Accessibilité | Le développeur frontend | La CI | Le développeur frontend et le designer | Déploiement bloqué |
| Charge, résilience | Le Lead Dev | Le Lead Dev, à la demande | Le Lead Dev et l'exploitation | Entrée dans le [plan de remédiation](docs/plan-remediation.md) |
| Qualité, sécurité | Règles SonarQube, CodeQL et Trivy | La CI | Le Lead Dev, responsable de la sécurité | Déploiement bloqué, ou risque accepté par écrit dans le plan |

Dans le POC, une seule personne tient tous ces rôles ; le tableau décrit l'organisation visée avec l'équipe.

Les consignes demandent au moins deux types de tests dans le pipeline. Trois y tournent : unitaire,
intégration et acceptation. Test d'acceptation en local (Docker requis) : comptes réels créés via
Identity (l'admin qui crée la catégorie confirme son email grâce au lien lu dans les logs de Notification),
chaque attente asynchrone bornée à 60 s avec un échec qui nomme l'étape manquante.

```bash
docker compose -f docker-compose.acceptance.yml up -d --build --wait
dotnet test src/Collector.sln --filter "Category=Acceptance"
docker compose -f docker-compose.acceptance.yml down -v
```

---

## 7. Pipeline CI/CD (GitHub Actions : implémenté dans `.github/workflows/`)

Un seul workflow, `pipeline.yml`, découpé en **jobs séparés par type d'étape** (plus lisible qu'un
seul gros job "qualité", et surtout plus proche du schéma attendu par les consignes) :
`test-backend-unit`, `test-backend-integration`, `test-acceptance`, `test-frontend` et `vulnerabilities`
tournent en parallèle, après `changes` qui détecte les parties modifiées, unitaires et intégration sont volontairement deux jobs
distincts (filtrés via `--filter "Category=Unit"` / `"Category=Integration"`, classes marquées
`[Trait("Category", ...)]`) pour voir immédiatement, dans l'UI GitHub Actions, lequel des deux types
échoue. `sonar` dépend des quatre jobs de tests (unitaires, intégration, acceptation, frontend,
inutile de lancer l'analyse si les tests de base échouent déjà) et réexécute son propre cycle
build/test côté .NET **et** côté frontend (Jest avec couverture, `sonar.javascript.lcov.reportPaths`),
redondant en apparence, mais requis : le scanner Sonar doit encadrer la compilation/les tests
elle-même (`sonarscanner begin`/`end`), impossible de le brancher après coup sur un build déjà fait
ailleurs. Une seule analyse Sonar couvre donc backend **et** frontend (pas deux projets séparés).
`build-and-push` exige (`needs:`) que les **six** jobs de qualité aient réussi : un test ou un scan
en échec bloque tout déploiement, pas juste un warning affiché à côté. Tous les jobs de qualité
tournent sur PR et push ; `build-and-push` et les déploiements ne tournent que sur push (jamais
sur une PR).

En plus des trois `deploy-dev/uat/prod`, cinq jobs tournent **en parallèle d'eux (et entre eux) avec
les mêmes conditions de déclenchement** (push develop -> dev, push master -> uat, release publiée ->
production avec approbation reviewer) : `deploy-prometheus`, `deploy-kube-state-metrics`,
`deploy-headlamp`, `deploy-grafana` (un par chart, tous dans le namespace `collector-monitoring`,
séparés pour qu'un timeout readiness sur l'un n'empêche pas les 3 autres et qu'on voie immédiatement
lequel est en cause) et `deploy-airflow` (DAGs vers l'instance dev pour develop/master, prod pour une
release, voir `infra/airflow/README.md`). Chaque push/release modifiant un chart de monitoring ou un
DAG est donc redéployé sans action manuelle ; les pods redémarrent seuls quand leur config change
(annotation `checksum`).
Hors `pipeline.yml` : `codeql.yml` (analyse statique C# et TypeScript) et Dependabot (NuGet, npm, Docker,
Actions). Le job `build-and-push` publie aussi un SBOM CycloneDX par image.

```mermaid
flowchart TD
    A["push / PR (develop, master)"] --> CH["changes<br/>parties modifiées"]
    CH --> B["test-backend-unit<br/>xUnit"]
    CH --> B2["test-backend-integration<br/>WebApplicationFactory + SQL Server (Testcontainers)"]
    CH --> AC["test-acceptance<br/>images réelles + RabbitMQ (docker compose)"]
    CH --> C["test-frontend<br/>lint, Jest, axe-core, build"]
    CH --> D["vulnerabilities<br/>NuGet + npm audit"]
    B --> E["sonar<br/>Quality Gate + 0 défaut grave<br/>+ ratio de dette ≤ 5 %"]
    B2 --> E
    AC --> E
    C --> E
    E --> F["build-and-push (push uniquement)<br/>needs : les 6 jobs qualité<br/>6 images → GHCR"]
    D --> F
    F --> S["scan-images<br/>Trivy (High/Critical bloquants) + SBOM CycloneDX"]
    S --> G{"Branche ?"}
    G -->|"develop"| H["deploy-dev<br/>helm upgrade, namespace collector-dev"]
    G -->|"master"| I["deploy-uat<br/>helm upgrade, namespace collector-uat"]
    S --> K["deploy-prometheus, deploy-kube-state-metrics,<br/>deploy-headlamp, deploy-grafana<br/>namespace collector-monitoring"]
    S --> L["deploy-airflow<br/>DAGs collector_* par SSH"]
    R["release publiée (tag depuis master)"] --> S2["scan-images<br/>images déjà publiées, sans nouveau build"]
    S2 --> J["deploy-prod<br/>approbation d'un relecteur, namespace collector-prod"]
    S2 --> K
    S2 --> L
```

**Séparation stricte des deux magasins de secrets** (décision 2026-10-15, voir section 4) :
- **GitHub** (Secrets de **repo** : une seule valeur de chaque, les 3 environnements tournant sur
  le même cluster physique) : uniquement des secrets d'**infra CI/CD**, `KUBE_CONFIG_B64` (accès
  au cluster), `INFISICAL_CLIENT_ID`/`INFISICAL_CLIENT_SECRET` (clientId/clientSecret de la
  Machine Identity Infisical), `SONAR_HOST_URL`/`SONAR_TOKEN`. Le pipeline ne lit **jamais** de
  secret applicatif depuis Infisical : il décode `KUBE_CONFIG_B64` pour parler au cluster, et passe
  `INFISICAL_CLIENT_ID`/`SECRET` à Helm via `--set-string` pour (re)créer le Secret K8s
  `infisical-machine-identity` à chaque déploiement (`templates/infisical-machine-identity.yaml`),
  c'est tout ce dont l'opérateur Infisical a besoin pour s'authentifier lui-même ensuite.
- **Infisical** : uniquement des secrets **applicatifs** (`Jwt__SigningKey`,
  `MSSQL_SA_PASSWORD` et 5× `MSSQL_PASSWORD__<service>`, voir section 4, `RabbitMq__UserName`/`Password`).
  Ils ne transitent **jamais** par ce
  pipeline : l'Infisical Secrets Operator, installé une fois au niveau cluster, les synchronise lui
  même en continu depuis Infisical vers le Secret K8s de chaque namespace
  (`resyncInterval: 60`, `templates/infisical-secret.yaml`) : changer une valeur dans Infisical la
  propage automatiquement en ~60s, sans passer par la CI.

**Automatisation du changement de serveur** : si le serveur change (fait le 2026-12-30), seul
`KUBE_CONFIG_B64` doit être mis à jour dans GitHub Secrets : le prochain push redéploie et
reprovisionne automatiquement `infisical-machine-identity` dans les 3 namespaces (plus de
`kubectl create secret` manuel). Seuls les prérequis vraiment cluster-level (Traefik, cert-manager,
l'opérateur Infisical lui-même) restent une installation manuelle unique sur le nouveau cluster,
voir `infra/helm/collector/README.md`.

---

## 8. Sécurité (DevSecOps)

- **HTTPS/TLS** de bout en bout : cert-manager + Let's Encrypt sur l'Ingress K3s (nécessite un nom de
  domaine, voir questions ouvertes).
- **AuthN/AuthZ** : JWT maison émis par Identity, **vérifié indépendamment par chaque service**
  (Traefik ne fait que TLS + routage, pas de validation JWT centralisée, évite un point de défaillance
  unique) + policies par rôle (acheteur/vendeur/admin).
- **Secrets** : Infisical (pas de secret en clair dans le repo ni dans les manifests K8s, injection
  via opérateur Infisical ou init-container).
- **Scan de vulnérabilités** : dépendances (NuGet/npm audit) + images Docker (Trivy) dans le pipeline.
- **Authentification renforcée** : rate limiting par IP sur `/auth/*` (anti brute force), JWT d'accès 15 min,
  refresh tokens opaques à usage unique (seul leur hash SHA-256 est stocké) avec détection de rejeu (rejeu d'un
  jeton révoqué = révocation de toute la famille), `/auth/logout`.
- **Traçage des connexions refusées** : chaque refus de `/auth/login` (identifiants invalides, compte suspendu,
  limite atteinte) part dans Omnia en warning avec sa cause et un email haché (HMAC, jamais d'email ni de mot de
  passe en clair), via le pont `ILogger` plafonné à 60 logs/min (`LoginFailureLog.cs`). Les rejets de la limite
  sur les autres routes `/auth/*`, ou avec un corps illisible ou de plus de 4 Ko, sont tracés avec la route, sans hash.
- **Autorisation** : un vendeur ne publie que sous son nom et ne modifie que ses prix (403 sinon, testé) ;
  une commande n'est lisible que par son acheteur et son vendeur (404 pour un tiers).
- **Paiement** : carte et RIB envoyés directement du navigateur à Stripe (aucune donnée de carte ni bancaire chez Collector), webhook à
  **signature HMAC vérifiée** (rejeu et falsification testés), traitement idempotent.
- **Réseau** : NetworkPolicies Helm (refus par défaut ; SQL Server et AMQP réservés aux services, donc fermés au
  frontend ; `/metrics` sur un port dédié jamais routé par Traefik).
- **Moindre privilège** : un utilisateur SQL par service, limité à sa base ; chaque pod ne reçoit que ses propres
  secrets, et le frontend aucun.
- **Photos des articles** : format vérifié sur les octets (SVG et HTML refusés), 5 photos de 2 Mo au plus, métadonnées
  dont la position GPS supprimées par le navigateur du vendeur.
- **Endpoints de maintenance** `/internal/*` : clé partagée (comparaison à temps constant), désactivés sans
  clé, restriction d'IP optionnelle sur Traefik (`maintenance.allowedCidrs`).
- **Supply chain** : Dependabot, CodeQL, scan Trivy des images, SBOM CycloneDX par image.
- **Anti-contournement paiement** : filtrage/masquage des patterns email/téléphone dans le chat,
  **implémenté** (`Chat.Api/Domain/PersonalDataFilter.cs`, regex appliquée à l'envoi d'un message, `ConversationEndpoints`).

**DevSecOps, étape par étape**

| Étape | Mesure de sécurité | Outil | Bloquant ? |
|---|---|---|---|
| Conception | Exigences de sécurité dans le [backlog](docs/backlog.md), décisions tracées en [ADR](docs/adr/README.md) | Revue du Lead Dev | Non |
| Développement | Aucun secret dans le dépôt ; analyse statique C# et TypeScript | Infisical, CodeQL | Non |
| Dépendances | Mises à jour proposées ; paquets vulnérables refusés | Dependabot, NuGet, `npm audit` | Oui (High, Critical) |
| Test | Contrôle d'accès, jetons rejoués, webhooks falsifiés | xUnit (intégration) | Oui |
| Qualité | Vulnérabilités, points sensibles, dette | SonarQube | Oui |
| Construction | Image sans root, scan, inventaire des composants | Docker, Trivy, SBOM CycloneDX | Oui (High, Critical) |
| Déploiement | Secrets synchronisés, TLS, réseau fermé par défaut, approbation en production | Infisical, cert-manager, NetworkPolicies, GitHub | Oui (production) |
| Exploitation | Connexions refusées tracées, métriques, alertes | Omnia, Prometheus, Grafana | Non |
| Amélioration | Risques cotés et priorisés | [Plan de remédiation](docs/plan-remediation.md) | Non |

Il n'y a pas de contrôle avant commit : le premier contrôle automatique est la CI.

---

## 9. Indicateurs de qualité logicielle (ISO 25010)

> Seuils validés le 2026-12-13. Mesures de la CI du 2027-01-01 (`69b6b5f`, branche `develop`).

| Indicateur | Caractéristique ISO 25010 | Seuil | Mesure | Contrôle |
|---|---|---|---|---|
| Couverture de tests | Fiabilité, maintenabilité | ≥ 80 % | **89,1 %** (83,5 % le 2026-12-13) | Quality Gate, bloquant |
| Défauts graves ouverts (SonarQube : bloquants et critiques) | Maintenabilité | 0 | **14** le 2027-01-01 (3 bloquants, 11 critiques), corrigés le jour même | Job `sonar`, bloquant dès 1 |
| Vulnérabilités High ou Critical | Sécurité | 0 | **0** | NuGet, `npm audit` et Trivy, bloquants |
| p95 du catalogue à 50 utilisateurs | Efficacité | < 500 ms, moins de 1 % d'erreurs | **468 ms**, 0 erreur sur 28 085 requêtes (119 par seconde, 2027-01-01, sur dev). Premier passage, avant le nouveau réglage du CPU : 194 ms | k6 (`load-tests/demo.sh`), hors pipeline |

**Pourquoi pas le ratio de dette de SonarQube ?** Il divise le temps de correction des code smells par le temps d'écriture,
estimé à 30 min par ligne. Ici : 0,3 %. Le chiffre est flatteur, car ces 30 min ne valent pas pour un projet écrit avec
l'aide d'une IA. Le nombre de défauts graves dit quoi corriger. Le ratio reste un garde-fou du job `sonar` (5 % au plus).

**Rôle contre la dette** : la couverture limite les régressions, les défauts graves désignent le code trop complexe ou mal
testé, les vulnérabilités sont traitées avant livraison, et le p95 révèle une dérive invisible dans le code. Aucun ne voit la
dette d'architecture (outbox, migrations), suivie dans le [plan de remédiation](docs/plan-remediation.md).

**Axes d'amélioration**

1. Couvrir le code peu testé : `SmtpEmailSender` (39,5 %), `SalesMetrics` (48,3 %), `RabbitMqEventBus` (55,4 %).
2. Réduire les code smells mineurs et majeurs : leur nombre total est passé de 79 à 152 entre le 2026-12-13 et le 2027-01-01
   avec les nouvelles fonctions. Les 14 graves ont été traités en premier.
3. Réduire les pires temps de réponse : la moitié des réponses arrive en 23 ms, mais la plus lente a pris 2,8 s.

---

## 10. Structure de dossiers (scaffoldée le 2026-10-11)

```
/
├── README.md
├── global.json                     ← pin SDK .NET 10
├── docker-compose.yml              ← confort dev LOCAL uniquement (SQL Server x5 + RabbitMQ)
├── src/
│   ├── Collector.sln
│   ├── Directory.Build.props       ← TargetFramework net10.0, Nullable, InvariantGlobalization=false
│   ├── shared/
│   │   ├── Collector.Contracts/    ← DTOs d'événements RabbitMQ (ArticleSubmittedEvent, ...)
│   │   └── Collector.Messaging/    ← IEventBus/RabbitMqEventBus + RabbitMqConsumer<T> générique
│   ├── services/
│   │   ├── Identity/Identity.Api/      ← comptes, JWT + refresh tokens, rate limiting
│   │   ├── Catalog/Catalog.Api/        ← articles, commandes Stripe Connect, événements
│   │   ├── Chat/Chat.Api/              ← SignalR + filtrage anti-contournement
│   │   ├── Notification/Notification.Api/ ← centres d'intérêt, choix, emails et résumé quotidien
│   │   └── Moderation/Moderation.Api/  ← règles auto. + audit trail + IFraudDetector
│   │       (chaque *.Api/ contient : Dockerfile, appsettings.json, appsettings.Development.json)
│   └── frontend/web/                ← Next.js (App Router, TypeScript, Tailwind), Dockerfile
│       └── src/app/                 ← catalogue, login/register, compte, vendre, mes-articles, articles/[id],
│                                        notifications, commandes, cf. section 10.1
├── infra/
│   ├── helm/collector/             ← l'application (un chart, une values par environnement)
│   │   ├── Chart.yaml, values.yaml, values-dev.yaml, values-uat.yaml, values-prod.yaml
│   │   ├── README.md               ← prérequis cluster + clés Infisical attendues
│   │   └── templates/              ← services.yaml (Deployment+Service+HPA en boucle), sqlserver/, rabbitmq.yaml,
│   │                                  ingressroute.yaml, networkpolicies.yaml, infisical-secret.yaml, configmap.yaml
│   ├── prometheus/                 ← chart Prometheus (config dans files/prometheus.yml)
│   ├── kube-state-metrics/         ← chart : état des pods / réplicas / HPA
│   ├── grafana/                    ← chart Grafana (dashboards/ provisionnés, secrets Infisical)
│   ├── headlamp/                   ← chart : interface Kubernetes en lecture seule
│   └── airflow/                    ← DAGs collector_* + environments/ + deploy-dags.sh (vers l'Airflow existant)
├── load-tests/                     ← scripts k6 (catalog-read.js, browse.js) + ui/ (interface locale) + README
└── .github/workflows/
    ├── pipeline.yml                ← build/test/Sonar (.NET) + lint/build (frontend) -> build+push
    │                                   6 images GHCR, scan Trivy, SBOM -> déploiement dev/uat/prod + monitoring
    │                                   + Airflow en parallèle (bloqué si un test ou un scan échoue, voir section 7)
    ├── codeql.yml                  ← analyse statique C# / TypeScript
    └── dependabot.yml              ← mises à jour NuGet, npm, Docker, Actions
```

**État des tests** (CI du 2027-01-01, `69b6b5f`) : 136 tests unitaires, 208 tests d'intégration et 2 tests
d'acceptation .NET, 279 tests Jest, tous verts. Les tests d'intégration et d'acceptation demandent
Docker : ils tournent en CI.

---

## 10.1 Frontend Next.js : parcours implémenté (2026-10-13)

> Le parcours métier est câblé sur les API d'Identity, Catalog, Notification et Chat (section 5).

- `/` : catalogue public (visiteur, articles `Published` uniquement), filtres cumulables par mots, prix et catégorie
  (`GET /articles?q=&minPrice=&maxPrice=&categoryId=`).
- `/articles/[id]` : détail d'un article + statut de modération.
- `/login`, `/register` : Identity (`/auth/login`, `/auth/register`), JWT stocké côté client
  (`localStorage`, décodé pour en extraire `sub`/`email`/`display_name` : les rôles viennent
  directement de la réponse API, jamais décodés depuis le token).
- `/compte` : devenir vendeur, accès à ses ventes, copie de ses données et suppression du compte (RGPD).
- `/vendre` : publication d'un article (`POST /articles`), avec le gain annoncé avant l'envoi.
- `/mes-articles` : articles du vendeur (`GET /articles/mine`), **polling 3 s** pour voir en direct la transition
  `PendingReview → Published/Rejected` pilotée par Moderation via RabbitMQ.
- `/vendeurs/[id]` : page publique du vendeur (`GET /sellers/{id}`), notes et articles en vente.
- `/mot-de-passe-oublie`, `/nouveau-mot-de-passe` : demande du lien, puis choix du mot de passe.
- `/mentions-legales` : éditeur, contact et hébergeur.
- `/confidentialite` : données gardées, raisons, durées et droits.
- `/messages`, `/messages/[id]` : liste et conversation côte à côte, messages en direct. La livraison (payée, envoyée, reçue)
  s'affiche dans la conversation, avec les boutons d'envoi et de réception.
- `/commandes`, `/commandes/[id]` : commandes de l'acheteur et paiement par carte ; l'achat part de
  `/articles/[id]`.
- `/portefeuille` : solde du vendeur, mouvements, virement vers son RIB et saisie du RIB.
- `/admin` : back-office (rôle Admin) : catégories, articles, utilisateurs, messages du chat.
  En dev et uat, un onglet crée des données de démonstration (`global.demoData` du chart Helm ; catalogue et
  crédits des photos dans `src/frontend/web/public/demo`).
- `/notifications` : centres d'intérêt (ajout, liste, retrait) + liste des
  notifications in-app (`GET /notifications/{userId}`, `POST /notifications/{id}/read`).

**Glue backend indispensable ajoutée pour que le frontend fonctionne en local** (Identity, Catalog,
Notification uniquement, Moderation non appelé par le frontend pour l'instant) :
- CORS (`Cors:FrontendOrigin`, nouvelle clé de config, valeur dev `http://localhost:3000` dans
  `appsettings.Development.json` de chaque service ; **à définir via Helm/Infisical pour
  uat/prod une fois le nom de domaine du frontend connu**, voir questions ouvertes).
- `Properties/launchSettings.json` sur les 5 services (`dotnet run` sans Docker) pour leur donner un
  port HTTP fixe et pouvoir tous les lancer simultanément en local : Identity `5101`, Catalog
  `5102`, Chat `5103`, Notification `5104`, Moderation `5105`.

**Pour lancer le parcours complet en local** : démarrer `docker-compose up` (SQL Server x5 +
RabbitMQ), puis `dotnet run` dans chacun des 5 `src/services/*/*.Api/`, puis côté frontend copier
`src/frontend/web/.env.local.example` en `.env.local` et lancer `npm run dev` dans
`src/frontend/web/`.

**Tests Jest** : logique pure, composants, pages et accessibilité, lancés par `npm test -- --ci` dans le job
`test-frontend`.

---

## 11. Bonnes pratiques à respecter

- Pas de secret en clair dans le repo (ni `.env` commité) : tout via Infisical.
- 1 **base et 1 utilisateur SQL par service** : pas d'accès direct à la base d'un autre service
  (passer par son API ou par un événement RabbitMQ).
- Commits en Conventional Commits français avec scope (section 4) ; branches `develop`/`master` + release (section 4).
- Chaque service doit être démontrable/déployable indépendamment (image Docker + manifeste K8s dédié).
- Documenter chaque expérimentation technologique (protocole, environnement, résultats) au fil de
  l'eau plutôt qu'a posteriori : c'est noté explicitement (critère grille #1).
- Tous les Dockerfiles des services .NET attendent un **contexte de build = racine du repo** (pas le
  dossier du service), car ils doivent copier `global.json`, `src/Directory.Build.props` et les
  projets `src/shared/*` référencés. Toujours builder avec `-f src/services/<X>/<X>.Api/Dockerfile .`
  depuis la racine, jamais depuis le dossier du service.
- EF Core utilise `Database.EnsureCreated()` au démarrage (pas de migrations formelles), cohérent
  avec la consigne "rester au niveau du prototypage", mais à remplacer par de vraies migrations
  (`dotnet ef migrations add`) avant tout usage au-delà de la démo.
- Code applicatif **sans branchement conditionnel par environnement** : tout ce qui change entre
  dev/uat/prod vient de variables d'environnement (ConfigMap + Secret K8s), jamais d'un `if (env ==
  "prod")` dans le code C#/TS.

---

## 12. Questions ouvertes

> Toutes les questions ci-dessous doivent être tranchées avant ou pendant l'implémentation. Si une
> question est résolue en session, **déplacer la décision dans la section 4** et cocher ici.

### Priorité haute (bloquantes pour un vrai déploiement)
Toutes résolues et vérifiées en session le 2026-10-24 (accès réel au serveur OVH/k3s en direct) :
- [x] **Accès au cluster OVH** : `KUBE_CONFIG_B64` fonctionnel, déploiements CI réussis observés en direct.
- [x] **SonarQube auto-hébergé** : job `Analyse SonarQube` vert dans les runs CI inspectés.
- [x] **Infisical, environnements du projet** : opérateur synchronise 17 secrets sans erreur dans `collector-dev`.
- [x] **Infisical Secrets Operator + cert-manager** : les deux namespaces actifs, certificats Let's Encrypt valides sur les 3 domaines.
- [x] **Propriétaire GitHub réel** : images publiées sous `ghcr.io/rmurier/...`.
- [x] **Environnement GitHub "production"** : confirmé configuré par l'utilisateur.
- [x] **DNS romainmurier.com** : enregistrements créés, cert-manager valide les certificats Let's
      Encrypt pour les 3 domaines.

### Priorité moyenne
- [x] **Omnia (omnia-monitoring.com)** : SDK .NET maison (`OmniaClient`, HMAC-SHA256), intégré dans
      les 5 services (exceptions non gérées + login + alertes Grafana relayées). Flot de logs massif
      diagnostiqué et corrigé le 2026-10-24 (voir section 13).
- [x] **Fournisseur d'envoi d'email** (notifications) : **SMTP OVH**, voir section 4 "Email transactionnel".
- [x] **Outil de test de charge** : **k6** retenu (scénario `load-tests/catalog-read.js`, seuils p95 < 500 ms / erreurs < 1 %, voir `load-tests/README.md`).
- [x] **Convention de commits** : Conventional Commits en français avec scope, voir section 4.
- [x] **Repo GitHub public ou privé** : **public** (constaté le 2026-12-04), accessible au jury.
- [x] **Clés Infisical renseignées** (vérifié le 2026-12-12 : l'opérateur synchronise les secrets, les déploiements CI passent) avant le premier déploiement réel, uniquement des secrets
      **applicatifs** (liste complète dans `infra/helm/collector/README.md`) : `Jwt__SigningKey`,
      `MSSQL_SA_PASSWORD` et 5× `MSSQL_PASSWORD__<service>` (un mot de passe
      **distinct par service**, pas une valeur partagée), `RabbitMq__UserName`/`Password`.
      `KUBE_CONFIG_B64` n'est plus dans Infisical (voir section 4, décision "Séparation des
      secrets") : c'est un secret de **repo** GitHub désormais.
- [x] **Validation réelle des Dockerfiles** : les 6 images sont buildées, scannées (Trivy) et
      déployées par la CI (run vert du 2026-12-04 sur `develop`). Reste manuel : activer
      l'**intégration WSL de Docker Desktop** (`Settings → Resources → WSL Integration`) pour lancer
      `docker build` et les tests d'intégration Testcontainers en local.

### Priorité basse / à affiner en cours de route
- [x] Formation équipe (phase 1.1.3) : atelier interne OWASP Top 10 et formation Kubernetes (CKAD) pour
      les 2 dev confirmé·e·s, [docs/competences.md](docs/competences.md) (décision du 2026-12-13).
- [x] Cartographie des compétences nécessaires au projet : matrice compétences × équipe, niveaux 0 à 3
      (niveaux des 2 dev estimés), [docs/competences.md](docs/competences.md).
- [x] Seuils cibles des 4 indicateurs qualité (section 9), validés le 2026-12-13 ; p95 provisoire
      jusqu'au premier k6.
- [x] Back-office admin : routes `/admin` dans le même frontend Next.js avec garde de rôle (section 4).
- [x] i18n/accessibilité : **site en français et en anglais** depuis le 2027-01-01 (le choix « français uniquement » du 2026-12-05 est remplacé, section 4) ; accessibilité vérifiée par **axe-core** en CI (décision du 2026-12-05, initiative BMAD `_bmad-output/initiative-soutenance-janvier`).
- [ ] Jour exact de la soutenance (janvier 2027), pour affiner le planning des 3 phases.

---

## 12.1 Feuille de route : chantiers à ajouter (2026-10-19)

> Cases cochées = implémenté dans le code (mais pas forcément encore déployé : un push sur
> `develop` ou `master`, ou la publication d'une release, déclenche la CD). Les tests d'intégration (Testcontainers) de ces chantiers n'ont **pas pu
> être exécutés localement** (Docker/WSL indisponible) : ils sont validés par la CI. Ordre = priorité vis-à-vis de la grille d'évaluation.

### Étape 1 : Sécurité rapide (critère #8)
- [x] **Rate limiting** sur `/auth/login` et `/auth/register` (`AddRateLimiter`, Identity.Api)
- [x] **Refresh tokens** + JWT à durée de vie courte (`/auth/refresh`, `/auth/logout` = révocation)
- [x] **Headers de sécurité** HTTP (HSTS, CSP, X-Content-Type-Options, Referrer-Policy) côté frontend
- [x] **NetworkPolicies K8s** : SQL Server et RabbitMQ réservés aux services
- [x] **Dependabot + CodeQL** (`.github/dependabot.yml`, workflow `codeql.yml`)
- [x] SBOM (CycloneDX) publié en artefact du pipeline
- [x] Tests d'autorisation : un acheteur ne modifie pas le prix d'un article d'un autre vendeur ; un non-admin ne crée pas de catégorie

### Étape 2 : Observabilité (critère #5, #6)
Contrainte : tout sur le même serveur → stack minimale, **un seul namespace `collector-monitoring`**
qui surveille les 3 environnements. Pas d'ArgoCD (GitOps inutile : le pipeline fait déjà
`helm upgrade`), pas de Loki (logs = Omnia), pas d'Alertmanager.
- [x] `/metrics` (prometheus-net.AspNetCore) sur les 5 services .NET
- [x] Prometheus (rétention 2 j, scrape 30 s), ~200-300 Mo, `infra/prometheus` (chart dédié, config dans `files/prometheus.yml`)
- [x] Grafana avec dashboards provisionnés (p95, taux d'erreur, req/s, CPU/RAM pods, files RabbitMQ), ~100-150 Mo, `infra/grafana` (chart dédié, dashboards dans `dashboards/`, mot de passe admin dans Infisical `/monitoring`)
- [x] `metrics-server` (fourni par k3s) pour l'HPA
- [x] Intégration des logs vers Omnia : `AddOmniaLogging()` (Collector.Observability) transfère les logs `ILogger` >= Warning des 5 services vers `POST /api/log`, via une file bornée (1000) et un plafond de 60 envois/min (`Omnia:LogMinLevel`, `Omnia:MaxLogsPerMinute`) ; les logs jetés sont résumés en un seul log de synthèse
- [x] Dashboard Grafana « Argent des ventes » (`collector-ventes.json`) : total payé, reversé aux vendeurs, gardé en attendant la réception, frais de port, frais Stripe et ce qui reste à Collector (`collector_sales_euros`, relu en base par Catalog).
- [x] **kube-state-metrics** (`infra/kube-state-metrics`), cAdvisor et `remote-write` k6 dans Prometheus -> dashboard Grafana « Scalabilité » (charge k6, CPU/request vs seuil HPA, réplicas demandés/prêts, pods par état, latence p95)
- [x] **Headlamp** (`infra/headlamp`) : interface Kubernetes en lecture seule pour voir pods, HPA et événements en direct (jeton `view`)

### Étape 3 : Scalabilité démontrable (critère #5)
- [x] **HPA sur Catalog.Api** (1→3 pods, seuil CPU 70 %), HPA et limite de mémoire réduite en **dev uniquement** (`values-dev.yaml`) pour que la démo ne sature pas le serveur ; `requests` CPU à 50m (250m pour Catalog en dev), contrainte du nœud partagé (voir [plan de remédiation](docs/plan-remediation.md), L8)
- [x] **k6** dans `load-tests/` : scénarios `catalog-read` (`GET /articles`, lecture seule) et `browse` (catalogue + détail), seuils `p(95)<500ms` et `http_req_failed<1%`, lancés via l'interface `load-tests/ui`
- [x] Documenter dans le plan de remédiation que les limites dev sont réduites volontairement ([docs/plan-remediation.md](docs/plan-remediation.md), L8)

### Étape 4 : Paiement Stripe (fonctionnalité métier, critère #3)
Flux d'achat complet dans Catalog.Api (aucun endpoint de commande n'existait avant).
- [x] Entité `Order` (`Pending → Paid | Cancelled`, puis envoi confirmé par le vendeur et réception confirmée par l'acheteur) + `POST /orders`, `GET /orders/mine`, `GET /orders/{id}`
- [x] **Paiement par carte sur le site**, mode test (aucune donnée de carte ne transite chez nous) ; commission 5 %
- [x] Webhook `/webhooks/stripe` avec **vérification de signature**, passe la commande à `Paid` et publie `OrderPaidEvent`
- [x] Notification consomme `OrderPaidEvent` (acheteur + vendeur)
- [x] Frontend : bouton « Acheter », paiement dans la page de la commande
- [x] **Stripe Connect** : RIB du vendeur saisi sur le site (`/seller/payout-account`), commission 5 % réellement prélevée, vendeur payé après la réception et sans les frais de port, vendeur sans compte actif refusé
- [x] Clés Infisical : `Stripe__SecretKey`, `Stripe__PublishableKey`, `Stripe__WebhookSecret`

### Étape 4 bis : Traitements récurrents (Airflow)
- [x] Endpoints `/internal/*` protégés par clé `X-Maintenance-Key` (404 si `Maintenance__ApiKey` absente) : expiration des commandes `Pending`, purge des refresh tokens, rapport de commissions
- [x] 7 DAGs Airflow (`infra/airflow/dags/collector_*.py`, convention `{app}_config.py` / `{app}_{dag}.py` des dépôts omnia-airflow et porty-airflow), une tâche par environnement
- [x] CI/CD des DAGs vers le serveur Airflow existant (`infra/airflow/deploy-dags.sh`, job `deploy-airflow`, en parallèle de deploy-dev/uat/prod avec les mêmes conditions) : instance dev partagée par dev et uat, fichiers préfixés `collector_` à plat dans `dags/`
- [x] Interface locale de test de charge multi-environnements avec vue pods/HPA (`load-tests/ui`)

### Étape 5 : Extensibilité et finition
- [x] `IFraudDetector` (implémentation par règles + point d'extension pour un outil externe, répond à « build vs buy non tranché »)
- [x] i18n FR/EN ([ADR 0036](docs/adr/0036-site-en-francais-et-en-anglais.md)) + audit accessibilité axe-core en CI → epic `epic-accessibilite`
- [x] Test d'acceptation de bout en bout : soumission d'article → modération → notification (`src/tests/Collector.Acceptance.Tests`, job CI bloquant « Tests d'acceptation », voir section 6)
- [x] Back-office admin (`/admin`, rôle Admin) : catégories (création/suppression), retrait d'articles, suspension de comptes (retire les articles en vente et annule les paiements en cours), modération du chat (suppression douce + diffusion SignalR), revue BMAD (`bmad-code-review`) appliquée
- [x] ADR (`docs/adr/`) dérivés du tableau de la section 4 ([index](docs/adr/README.md))
- [ ] Vidéo de secours de la démo (à faire en dernier)

---

### Limites connues / dette assumée (à citer dans le plan de remédiation, phase 3)
Impact, priorité et piste de chaque limite : [docs/plan-remediation.md](docs/plan-remediation.md).

- **Commission 5 % réellement prélevée** (Stripe Connect, mode test) : Collector encaisse tout, puis verse au vendeur le prix de l'article moins `Order.CommissionAmount` (figée à la commande) quand l'acheteur confirme la réception ; commission et frais de port restent sur le compte plateforme. Un vendeur sans compte Connect actif ne peut pas vendre (`POST /orders` → 409). Limite : pas de remboursement/litige géré (voir ci-dessous).
- **Pas d'outbox transactionnelle** : si RabbitMQ est absent, tout évènement publié après le commit est perdu. Commande payée : pas de notification (le webhook rejoué est idempotent et ne le republie pas) ; article soumis : il reste en attente de contrôle ; inscription : pas d'email de confirmation. Solution : table outbox + publisher en tâche de fond.
- **Pas de remboursement automatique** : deux paiements du même objet sont empêchés par la base (un index unique n'autorise qu'une commande en attente ou payée par article) ; un paiement arrivé sur une commande annulée se rembourse à la main (alerte dans Omnia).
- **CSP avec `'unsafe-inline'`** sur `script-src` (hydratation Next.js) : passer à des nonces par requête.
- **`EnsureCreated`** : les tables `Orders` (Catalog) et `RefreshTokens` (Identity) sont ajoutées aux bases existantes par un SQL idempotent (`<Service>SchemaUpgrades`), à remplacer par de vraies migrations EF Core.
- **Prometheus sans persistance** (`emptyDir`, rétention 2 j) et alerting limité à une règle Grafana (redémarrages de pods) : choix assumé vu la RAM disponible.
- **JWT d'accès non révocable** avant expiration (15 min) ; seul le refresh token est révocable (`/auth/logout`, détection de rejeu). Le site déconnecte un compte suspendu en 30 s environ (`POST /auth/session`), mais son jeton reste accepté par les API : hors du site, il peut encore agir jusqu'à 15 min (publier un article, écrire dans le chat ; une connexion SignalR déjà ouverte reste active). Piste : Catalog et Chat tiennent la liste des comptes suspendus via `UserSuspendedEvent` et refusent ces actions.
- **Jetons dans `localStorage`** : un script injecté peut les lire. Piste : jeton de rafraîchissement en cookie `HttpOnly`.
- **Clé JWT symétrique partagée** par les quatre services qui vérifient les jetons : l'un d'eux compromis peut en fabriquer. Piste : signature asymétrique, clé privée dans Identity seul.
- **SQL Server unique par environnement** : sa panne arrête tous les services de l'environnement. Choix assumé pour un seul serveur (ADR 0032).
- **Sauvegarde une fois par jour** (ADR 0038) : jusqu'à 24 h de données perdues, copies non chiffrées sur le serveur Airflow.
- **Pas de `securityContext`** sur les pods applicatifs : les images tournent sans root, mais Kubernetes ne l'impose pas.

### Mise en service (actions manuelles restantes)

**DNS** (enregistrements A vers l'IP publique du serveur k3s ; ports 80/443 joignables pour Let's Encrypt) :

| Enregistrement | Sert à |
|---|---|
| `dev.collector.romainmurier.com`, `uat.collector.romainmurier.com`, `collector.romainmurier.com` | application (3 environnements) |
| `grafana.collector.romainmurier.com` | Grafana |
| `headlamp.collector.romainmurier.com` | Headlamp |

`airflow.romainmurier.com` et `dev.airflow.romainmurier.com` existent déjà (même VPS) et ne concernent pas le cluster.
Un wildcard `*.collector.romainmurier.com` couvre les quatre sous-domaines, pas `collector.romainmurier.com` lui-même.

**Secrets**
1. **Stripe** (mode test, **Connect activé**) : un endpoint webhook **par environnement**
   (`https://<domaine>/api/catalog/webhooks/stripe`, évènements `checkout.session.completed` et `checkout.session.expired`) donne
   chacun son propre `whsec_...` ; renseigner `Stripe__SecretKey`, `Stripe__PublishableKey` et `Stripe__WebhookSecret` dans le scope Infisical de l'environnement.
   Carte de test : `4000 0000 0000 0077` (argent disponible tout de suite pour le vendeur).
2. **Grafana** : `GRAFANA_ADMIN_PASSWORD` dans Infisical (environnement `prod`, dossier `/monitoring`) avant le premier déploiement,
   sinon le pod attend son Secret et le job échoue au bout de 5 min. Headlamp : jeton en lecture seule via
   `kubectl -n collector-monitoring get secret headlamp-viewer-token -o jsonpath='{.data.token}' | base64 -d`.
3. **Airflow** (instances existantes, aucune création) : secrets de repo GitHub `AIRFLOW_SSH_HOST`, `AIRFLOW_SSH_USER`,
   `AIRFLOW_SSH_PASSWORD` (+ `AIRFLOW_SSH_KNOWN_HOSTS` recommandé) ; une clé `Maintenance__ApiKey` par environnement, saisie dans Infisical
   **et** dans la Variable Airflow `collector_<env>_maintenance_key` (uat = scope Infisical `staging`). Détails : `infra/airflow/README.md`.

**Vérifications**
4. Le CNI de k3s applique bien les NetworkPolicy (`kubectl -n collector-dev get networkpolicy`, puis un pod `frontend` ne doit pas joindre `collector-sql:1433`).
5. Premier test de charge : installer k6 puis `node load-tests/ui/server.mjs` (voir `load-tests/README.md`). Si un panneau « k6 » du dashboard
   Scalabilité reste vide, vérifier les noms de métriques exposés par `remote-write` ; si les panneaux CPU restent vides, vérifier le job `cadvisor`.
6. Optionnel : `maintenance.allowedCidrs` (IP des serveurs Airflow) et `allowedCidrs` de Headlamp, qui demandent Traefik v3.

---

## 13. Journal des échanges clés

| Date | Décision/clarification |
|---|---|
| 2026-10-11 | Lecture des 3 documents sources. Choix initial d'une stack polyglotte (C# majoritaire + Next.js + Python/Django "pour la perf") : correction apportée : Django n'est pas un choix pertinent pour la performance brute. |
| 2026-10-11 | Utilisateur tranche : stack backend 100 % C#, pas de service Python pour l'instant. |
| 2026-10-11 | SQL Server uniquement, une base par service. Auth JWT maison. RabbitMQ comme broker. SonarQube auto-hébergé existant. Cluster K3s sur OVH déjà provisionné. GitHub + GitHub Actions. Frontend Next.js SPA complet. Échéance ~1-2 mois. |
| 2026-10-11 | Précision : une **instance SQL Server distincte par service** (pas une base/schéma sur une instance partagée), isolation complète, impact à vérifier sur le dimensionnement du cluster OVH. |
| 2026-10-11 | Diagrammes d'architecture et CI/CD convertis en Mermaid (rendu natif GitHub). |
| 2026-10-11 | Scaffolding complet demandé : 3 environnements (dev/uat/prod) sans changement de template entre eux, communication inter-services directe via K8s, Traefik (déjà présent sur le serveur OVH via k3s) retenu à la place d'un gateway custom YARP. Génération effective : 5 microservices .NET 10 (Identity, Catalog, Chat, Notification, Moderation) + librairies partagées (Collector.Contracts, Collector.Messaging/RabbitMQ), frontend Next.js (généré et buildé avec succès), chart Helm unique validé par `helm lint`/`helm template` sur les 3 environnements, workflows GitHub Actions ci.yml/cd.yml, docker-compose.yml pour le dev local. Docker indisponible dans cette session (pas d'intégration WSL) : Dockerfiles écrits mais non build-testés. |
| 2026-10-12 | Suite de la session scaffolding : installation du SDK .NET 10.0.100 en local (`~/.dotnet`) pour enfin vérifier le build réel, `dotnet build src/Collector.sln` passe (0 erreur/warning, 12 projets). Tests lancés : les suites unitaires pures (`PersonalDataFilterTests` 6/6, `AutomatedModerationRulesTests` 4/4) passent ; les suites d'intégration (Testcontainers/SQL Server) échouent avec `DockerUnavailableException`, cause identifiée : Docker Desktop est installé côté Windows mais son intégration WSL n'est pas activée pour cette distro (réglage GUI utilisateur, hors de portée du terminal). Documentation (sections 10, 12, 13) resynchronisée avec cet état réel vérifié : les mentions précédentes "aucun test écrit" étaient obsolètes, les fichiers de test existaient déjà dans le commit `init: first commit`. |
| 2026-10-13 | Développement du parcours métier frontend demandé en priorité (plutôt que Phase B événementielle ou tests manquants, voir choix explicite). Squelette `create-next-app` remplacé par les pages réelles catalogue/login/register/compte/boutique/notifications câblées sur Identity+Catalog+Notification (détail section 10.1) ; achat et chat exclus car respectivement non supportés côté backend et hors fil rouge retenu. CORS + `launchSettings.json` (ports fixes) ajoutés aux services concernés pour permettre l'exécution locale multi-services. `npm run build`/`lint` vérifiés verts après correction d'un conflit entre le SPA 100% client et les flags expérimentaux `cacheComponents`/`partialPrefetching` du scaffold (désactivés, inutiles ici). Commit poussé sur `origin/master`. |
| 2026-10-14 | Mise en place du pipeline CI/CD multi-env demandée : `develop`→dev, `uat`→uat, `master`→prod (le repo utilise `master`, pas `main`, bug latent corrigé au passage, le trigger `main` ne s'était jamais déclenché). `cd.yml` repensé en push direct sur les 3 branches (schéma tag `v*` abandonné, tag d'image toujours `sha-<courte>`), `deploy-prod` reste protégé par l'environnement GitHub "production" (reviewer requis). `ci.yml` aligné sur les mêmes 3 branches. Domaine réel fourni par l'utilisateur (`romainmurier.com`) : `dev.collector.romainmurier.com` / `uat.collector.romainmurier.com` / `collector.romainmurier.com`, remplace les placeholders `CHANGE_ME.example.com` dans les 4 fichiers `values*.yaml`. `helm lint`/`helm template` revérifiés verts sur les 3 environnements avec les nouveaux domaines. Questions ouvertes "nom de domaine" et "stratégie de branches" déplacées en section 4 (résolues) ; ajout de deux nouvelles questions ouvertes : création des enregistrements DNS chez le registrar de `romainmurier.com`, et mise à jour de `Cors:FrontendOrigin` pour uat/prod maintenant que les domaines sont connus. |
| 2026-10-14 | Docker/WSL toujours indisponible dans cette session (vérifié à nouveau, inchangé depuis le 2026-10-12), tests d'intégration C# toujours bloqués, pas une régression. Mise en place de Jest côté frontend (config absente malgré les dépendances déjà présentes dans `package.json`) : `jest.config.js`/`jest.setup.ts`, 5 suites/12 tests (logique pure + rendu composants), intégrés à `ci.yml`. Au passage, `npm install` a dû être relancé car `node_modules/.bin/jest` manquait malgré la présence du package dans `node_modules/jest`, lockfile désynchronisé d'une session précédente. |
| 2026-10-15 | Utilisateur remarque que `KUBE_CONFIG_B64` était dupliqué 3× dans Infisical (dev/uat/prod) alors que les 3 environnements tournent sur le **même cluster OVH physique** : ce n'est pas un secret qui varie par environnement, contrairement aux secrets applicatifs. Décision : séparation stricte actée en section 4, GitHub (secrets d'**environnement**, un par dev/uat/production) pour les secrets d'infra CI/CD (`KUBE_CONFIG_B64`, `SONAR_*`), Infisical pour les seuls secrets applicatifs, synchronisés en continu vers K8s par l'opérateur (`resyncInterval: 60`) indépendamment de la CI. `cd.yml` : suppression du step `Infisical/secrets-action` dans les 3 jobs de déploiement, lecture directe de `secrets.KUBE_CONFIG_B64`. Conséquence identifiée : `INFISICAL_CLIENT_ID`/`INFISICAL_CLIENT_SECRET` (créés en GitHub Secrets lors du setup initial) ne sont plus utilisés par la CI, à supprimer ou réutiliser pour le Secret K8s `infisical-machine-identity` de l'opérateur. Point de vigilance signalé (non corrigé, vérification utilisateur requise) : `infisical.projectId` dans `values.yaml` contient un UUID alors que le champ CRD `projectSlug` attend le slug lisible du projet. |
| 2026-10-15 | Utilisateur conteste le choix "secret d'environnement" pour une valeur strictement identique dans les 3 environnements : révision, le job `deploy-prod` est déjà bloqué par l'approbation reviewer via `environment: production` (barrière indépendante de l'emplacement du secret), donc dupliquer la valeur n'apportait pas le bénéfice annoncé. `KUBE_CONFIG_B64` redevient un secret de **repo** unique (aucun changement de code requis, `secrets.KUBE_CONFIG_B64` résout pareil dans les deux cas). Demande complémentaire : automatiser la liaison cluster↔Infisical pour qu'un changement de serveur ne nécessite aucune étape manuelle, ajout de `templates/infisical-machine-identity.yaml` (Secret K8s provisionné à chaque déploiement Helm, alimenté par `cd.yml` via `--set-string` depuis les GitHub Secrets `INFISICAL_CLIENT_ID`/`INFISICAL_CLIENT_SECRET`, réutilisés plutôt que supprimés), qui remplace le `kubectl create secret` manuel documenté jusque-là. Recherche web sur le CRD `InfisicalSecret` : `secretsScope` accepte `projectId` **ou** `projectSlug` (un seul des deux) : correction du template `infisical-secret.yaml` pour utiliser `projectId` (la valeur déjà présente dans `values.yaml` est bien un UUID de projet, pas un slug à chercher ailleurs). `helm lint`/`helm template` revérifiés verts sur les 3 environnements avec ces changements. |
| 2026-10-16 | Utilisateur pointe deux problèmes en préparant les clés Infisical applicatives. (1) `MSSQL_SA_PASSWORD` partagé entre les 5 StatefulSets SQL Server annulait une partie du bénéfice de l'isolation par instance, corrigé en clés distinctes `MSSQL_SA_PASSWORD__<service>` (`templates/sqlserver/statefulsets.yaml`, `infra/helm/collector/README.md`, section 4). (2) `Jwt__SigningKey` générée avec `openssl rand -base64 64` sort sur 2 lignes (wrap par défaut à 64 caractères), à risque si le `\n` est géré différemment selon la couche (Infisical → Secret K8s → config .NET), recommandation de générer avec `| tr -d '\n'` pour une valeur sur une seule ligne. `global.imageRegistry` fixé à `ghcr.io/rmurier` ; bug latent corrigé au passage dans `cd.yml` (`github.repository_owner` gardait la casse réelle `RMurier`, incompatible avec les noms de repo GHCR qui doivent être en minuscule). |
| 2026-10-16 | Session de mise en place infra en direct avec l'utilisateur sur un second serveur ("Omnia", maison, Tailscale, 31 Gi RAM/4 cores, bien plus confortable que le petit VPS OVH 11 Gi initialement prévu) : k3s installé, runner GitHub Actions self-hosted enregistré comme service systemd, cert-manager + `ClusterIssuer letsencrypt` (HTTP-01) créés, Infisical Secrets Operator installé via Helm. Clarification sur le critère grille #5 ("environnement managé") après lecture du texte exact de `Grille_eval_...xlsx` : la distinction porte sur l'orchestration (K3s/Helm/CI-CD) vs. "s'exécute en local sur l'hôte", pas sur l'hébergeur physique, héberger sur Omnia ne pénalise donc pas ce critère, contrairement à ce qui avait été dit par précaution dans l'échange précédent. Demande de fusionner `ci.yml`/`cd.yml` en un seul fichier avec tests bloquants pour le déploiement : remplacés par `pipeline.yml` unique, `build-and-push` et les 3 jobs de déploiement dépendent désormais explicitement (`needs: [backend, frontend]`) des jobs de qualité : un test en échec bloque tout déploiement. `cd.yml` passé en `runs-on: self-hosted` pour les 3 jobs de déploiement (le kubeconfig par défaut de k3s, avec son `127.0.0.1`, fonctionne tel quel puisque le job tourne localement sur Omnia). Reste en attente : vérification IP publique/CGNAT et port forwarding 80/443 chez l'utilisateur (pas faisable à distance), DNS, SonarQube. |
| 2026-10-16 | `pipeline.yml` découpé en jobs séparés par type d'étape (`test-backend-unit`, `test-backend-integration`, `test-frontend`, `vulnerabilities`, `sonar`) à la demande de l'utilisateur. Runs CI successifs sur `develop` ont révélé 2 vrais bugs applicatifs (pas des soucis d'infra) : (1) `Collector.Testing` (librairie de fixtures partagées, pas un projet de tests) détecté par erreur par `dotnet test` faute de `IsTestProject=false`, plantait sur une résolution d'assembly Azure.Core au lieu d'être simplement ignoré. (2) Catalog.Api.Tests échouait en 500 sur la création d'articles, message d'exception ajouté aux tests (`AssertStatusAsync` avec corps de réponse) pour diagnostiquer : `System.ArgumentNullException` dans `Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub))`, causé par le remapping par défaut de `JwtSecurityTokenHandler` du claim court "sub" vers l'URI long historique, `options.MapInboundClaims = false` manquant sur `AddJwtBearer`. Même pattern trouvé et corrigé dans Identity.Api (`/auth/become-seller`) et Chat.Api (`ChatHub`), jamais détecté avant faute de tests d'intégration exécutables (Docker indisponible jusqu'ici). Ajout de `.runsettings` (`MaxCpuCount=1`) pour éviter que les 5 projets de tests d'intégration lancent leurs conteneurs SQL Server simultanément sur un runner CI modeste. À la demande de l'utilisateur, le job `sonar` couvre désormais aussi le frontend (Jest `--coverage` → lcov, `sonar.javascript.lcov.reportPaths`), une seule analyse Sonar pour les deux au lieu d'un scan .NET isolé. |
| 2026-10-16 | Utilisateur remarque que le job `vulnerabilities` avait une étape NuGet (`dotnet list package --vulnerable`) qui ne bloquait jamais rien, code de sortie 0 même en présence d'une vraie vulnérabilité, contrairement à `npm audit --audit-level=high` côté frontend. Trouvé au passage : `System.Security.Cryptography.Pkcs` 9.0.4 (transitif via `Microsoft.IdentityModel.*`, utilisé par Identity/Catalog/Chat/Notification pour la validation JWT) a 2 CVE réelles (High GHSA-846f-f764-76mx, Moderate GHSA-2fmv-rv2c-59x7), corrigé par un pin repo-wide vers 9.0.21 dans `Directory.Build.props`. Politique de blocage précisée par l'utilisateur : erreur visible systématiquement, mais blocage uniquement si la gravité le justifie. Les codes d'audit NuGet exposant déjà la gravité exacte (NU1901 Low / NU1902 Moderate / NU1903 High / NU1904 Critical), `dotnet restore` du job `vulnerabilities` passe désormais `-p:WarningsAsErrors=NU1903%3BNU1904` (le `;` doit être encodé `%3B`, la CLI dotnet le traite sinon comme séparateur entre propriétés `-p:`), Low/Moderate restent des warnings visibles non bloquants, High/Critical font échouer le job. Comportement vérifié dans les deux sens (repin temporaire vers 9.0.4 → restore échoue bien, code de sortie 1 ; repassé à 9.0.21 → 0 warning). |
| 2026-10-19 | Feuille de route (section 12.1) puis implémentation des étapes 1 à 4 + `IFraudDetector`, sans commit ni push (la CD se déclenche au push). **Sécurité** : rate limiting `/auth/*` (fenêtre fixe par IP, `X-Forwarded-For` derrière Traefik), refresh tokens à rotation + détection de rejeu (hash SHA-256 en base) et JWT d'accès ramené à 15 min, headers de sécurité + CSP prod côté Next.js, NetworkPolicies Helm (default-deny, SQL joignable uniquement par son service, RabbitMQ AMQP uniquement par les services, solver cert-manager autorisé), Dependabot, CodeQL, SBOM CycloneDX. Au passage, trou d'autorisation corrigé dans Catalog : n'importe quel utilisateur authentifié pouvait publier dans la boutique d'un autre et modifier le prix de son article (`403` désormais, 2 tests). **Observabilité** : `/metrics` (prometheus-net) sur port dédié 9090 non routé par Traefik, charts `infra/prometheus` et `infra/grafana` (Prometheus rétention 2 j + Grafana avec dashboard provisionné, ~300-500 Mo au total, pas d'ArgoCD/Loki/Alertmanager), job `deploy-monitoring`. **Scalabilité** : HPA Catalog (dev uniquement, `requests` CPU 50m pour une démo visible sans saturer le serveur) + scénario k6 `load-tests/catalog-read.js`. **Stripe** : `Order` + Checkout hébergé (mode test) derrière `IPaymentGateway`, webhook à signature vérifiée et idempotent, `OrderPaidEvent` consommé par Notification, pages `/commandes`. Choix : Checkout hébergé plutôt qu'Elements (aucune donnée de carte chez nous). Les 22 tests unitaires .NET (dont 6 sur la vraie vérification de signature Stripe) passent, ainsi que les 73 tests Jest (16 suites) ; les tests d'intégration ajoutés ne sont pas exécutables en local (Docker/WSL) et restent à valider en CI. |
| 2026-10-24 | **Diagnostic du flot de logs Omnia** (symptôme initial : "trop de logs pour accéder à Omnia"). Root cause trouvée en direct sur le serveur OVH : `RabbitMqConsumer.HandleDeliveryAsync` nackait sans limite avant le commit `4d36cca` (22/10), déjà corrigé dans `develop`, mais **jamais réellement déployé sur `collector-dev`** à cause d'une race condition CI/CD : deux push rapprochés (`2f55f04` puis `4d36cca`) ont fait tourner leurs jobs `deploy-dev` sur le runner self-hosted unique dans le désordre, le plus ancien finissant après le plus récent et écrasant silencieusement son déploiement. **Fix** : ajout de `concurrency: { group: deploy-dev/uat/prod }` sur les 3 jobs de déploiement applicatif dans `pipeline.yml` (pattern déjà présent sur les jobs infra, absent ici) ; redéploiement forcé du commit `4d36cca` pour remettre `collector-dev` à jour. Changement **non commité/poussé** (décision utilisateur en attente). Accès direct à la BDD Omnia (SQL Server, namespace `omnia` du cluster) débloqué en parallèle : NodePort 31434 bloqué par une règle `iptables` (table `raw`) en liste blanche sur une seule IP historique, ajout d'une exception pour la plage Tailscale (`100.64.0.0/10`), persistée dans `/etc/iptables/rules.v4`. |
| 2026-10-24 | **Revue des livrables attendus** (relecture des 3 PDF/XLSX sources + grille d'évaluation). Décisions actées (voir section 4) : licence SQL Server prod non traitée (accepté, hors périmètre académique), CORS uat/prod non traité (accepté, limite connue), environnement GitHub "production" confirmé opérationnel. **Email transactionnel implémenté** : SMTP OVH (`SmtpEmailSender` dans Notification.Api), résolution de l'email via un nouvel endpoint interne `GET /internal/users/{id}/email` sur Identity.Api (même mécanisme `X-Maintenance-Key`). Reste à: renseigner `Smtp__Host/Port/User/Password/From` dans Infisical (les 3 environnements) ; rédiger le protocole d'expérimentation (critère #1), le plan de remédiation formel (critère #8) et finaliser les 4 indicateurs qualité (section 9, actuellement brouillon, piste proposée : s'appuyer sur Prometheus/Grafana existants (p95, taux d'erreur) + SonarQube (maintenabilité/dette technique) + Omnia (fiabilité, taux d'exceptions) plutôt que de nouveaux outils). |
| 2026-10-24 | **Confirmation d'email** demandée par l'utilisateur juste après le SMTP. Implémenté en suivant les patterns déjà en place plutôt qu'un nouveau mécanisme : `ConfirmationToken` (clone de `RefreshToken`), événement `EmailConfirmationRequestedEvent` publié par Identity (nouvelle dépendance à `Collector.Messaging`/`Collector.Contracts`, absente jusqu'ici de ce service) et consommé par Notification (nouveau `EmailConfirmationRequestedConsumer`, même structure que `OrderPaidConsumer`). Lien de confirmation = `Identity:PublicBaseUrl` (nouveau, domaine public via Traefik) distinct d'`Identity:InternalBaseUrl` (DNS interne, déjà utilisé pour la résolution d'email SMTP). DAG `collector_purge_confirmation_tokens` ajouté (copie conforme de `collector_purge_refresh_tokens`, repris automatiquement par `deploy-dags.sh` qui glob `collector_*.py`). Vérifié : les tests d'intégration Identity n'ont pas besoin d'un vrai RabbitMQ, `SqlServerWebApplicationFactory` (Collector.Testing) remplace déjà `IEventBus` par un `FakeEventBus` pour tous les services qui en héritent. **Non commité/poussé** (décision utilisateur en attente), 0 erreur de build sur Identity.Api / Notification.Api / leurs projets de tests. |
| 2026-10-20 | Suite de la feuille de route. **Commission réellement prélevée** (exigence utilisateur, même en démo) : passage de Stripe Checkout simple à **Stripe Connect Express** (destination charge + `application_fee_amount`), commission figée dans `Order`, onboarding vendeur, vendeur sans compte actif refusé. **Airflow** : l'utilisateur a déjà deux instances (`/opt/airflow-dev`, `/opt/airflow-prod` sur le même VPS) alimentées par les dépôts `omnia-airflow` / `porty-airflow` : DAGs refaits selon leur convention (`collector_config.py`, un fichier par DAG, id = nom de fichier, fichiers à plat préfixés), dev **et** uat sur l'instance dev par `expand`, endpoints `/internal/*` protégés par clé, déploiement par `deploy-dags.sh` (n'écrit et ne supprime que `collector_*`). **Erreur corrigée** : un premier constat (« les workflows omnia/porty effacent des fichiers d'autres projets ») venait de clones locaux périmés : les dépôts distants étaient déjà corrigés ; rien n'a été poussé dans ces dépôts. **Monitoring** : charts séparés `infra/prometheus`, `infra/grafana`, `infra/kube-state-metrics`, `infra/headlamp`, mot de passe Grafana dans Infisical, redémarrage automatique des pods sur changement de config ; déploiements monitoring et Airflow **en parallèle** de deploy-dev/uat/prod avec les mêmes conditions. **Scalabilité visible** : dashboard Grafana « Scalabilité » (charge k6, CPU rapporté au request vs seuil HPA, réplicas demandés/prêts, pods par état), Headlamp en lecture seule, interface locale de test de charge multi-environnements avec envoi des métriques k6 à Prometheus. Routes Traefik (HTTPS + redirection HTTP) pour Grafana et Headlamp. Rien n'est commité ni poussé dans ce dépôt ; aucun de ces éléments n'a été exécuté sur le cluster. |

---
| 2026-12-04 | BMAD Method v7 installé (agents dans `.claude/skills`, config `_bmad/`, orchestrateur bmad-loop) ; `AGENTS.md` créé et importé par `CLAUDE.md`. Fins de ligne LF imposées par `.gitattributes` (dépôt renormalisé). Dependabot : seules les montées patch/mineures retenues (#33), majeures écartées (Stripe.net 53, .NET 11, Node 26, TypeScript 7, ESLint 10, Jest 30). Sonar exclut l'outillage BMAD ; image frontend durcie par `apk upgrade` (Trivy). Soutenance fixée en janvier 2027. |
| 2026-12-27 | **SQL Server** : l'utilisateur juge quinze instances démesurées ; une instance par environnement, une base et un utilisateur par service (ADR 0032). **Secrets** : chaque pod ne reçoit plus que les siens. **Photos d'article** : 1 à 5 par article, stockées en base par Catalog. **Expérimentation RabbitMQ** menée sur un K3s local (`docs/experimentation.md`). |
| 2026-12-31 | **Paiements entièrement sur le site** (exigence utilisateur, révise l'ADR 0021) : champs carte dans la page de commande, identité et RIB du vendeur saisis dans « Mon compte », vendeur sans accès à Stripe. **Double vente corrigée** : réservation en base avant l'appel à Stripe, avec un index unique. |
| 2026-12-31 | **Pas de boutique à l'écran, RGPD, livraison dans les messages** (demandes utilisateur). Un vendeur publie un article sans créer de boutique (ADR 0033). Chacun peut copier ses données et supprimer son compte ; `UserDeletedEvent` fait effacer le reste par Catalog, Chat et Notification (ADR 0034). Chat écoute les événements de commande et écrit chaque étape dans la conversation. |
| 2026-12-31 | **Notes, profil, recherche** (demandes utilisateur) : notes de 1 à 5 après réception, mot de passe oublié, changement de nom et de mot de passe, recherche par mots, prix et catégorie, numéro de suivi simulé, commission sur l'article seul, mentions légales. Pas de bouton de réclamation : absent du sujet. |
| 2027-01-01 | **Offres, page du vendeur, remise à zéro** (demandes utilisateur) : achat et offres de prix dans les messages, page publique du vendeur (`/vendeurs/[id]`) avec ses notes et ses articles, bouton « Tout effacer » du back-office en dev, photos sans cadre clair. |
| 2027-01-01 | **Popup d'offre, recommandations, modification d'article** (demandes utilisateur) : « Faire une offre » ouvre une fenêtre, depuis l'article ou la conversation ; rangée « Pour vous » ; « Modifier » et « Retirer » dans « Mes articles » ; `load-tests/demo.sh` pour montrer la montée en charge. |
| 2027-01-01 | **Choix des notifications** (demande utilisateur) : email immédiat, résumé quotidien ou rien, par sujet ; une offre de prix prévient l'autre personne sur le site et par email ; les notifications mènent à la page concernée. |
| 2027-01-01 | **Site en français et en anglais** (demande utilisateur) : toutes les pages, messages d'erreur et notifications, prix et dates au format de la langue. Un test échoue si un texte du site n'a pas sa traduction. Publicité ciblée gardée pour le PMV2. |
| 2027-01-01 | **Test de charge et défauts graves** : 50 visiteurs sur dev, p95 de 194 ms, 0 erreur ; `requests` CPU de Catalog relevé à 250m en dev, égal à sa limite : 100 % est tout le CPU alloué au pod. Second passage avec ce réglage : p95 de 468 ms, 0 erreur. Grafana : filtre par environnement sur les trois tableaux. L'indicateur « ratio de dette » est remplacé par le nombre de défauts graves ; les 14 ouverts sont corrigés et le pipeline bloque dès qu'il y en a un. |
| 2027-01-02 | **Modération automatisée au maximum** : trois verdicts (accepté, refusé, à vérifier), photos analysées par un modèle local, coordonnées refusées dans les annonces, onglet « Modération » du back-office avec photos (ADR 0037). |
| 2027-01-02 | **Sauvegarde quotidienne** (demande utilisateur) : DAG `collector_db_backup`, un ZIP par base sur le serveur Airflow, 31 copies, restauration par une commande du service (ADR 0038). |

*Ce README doit rester synchronisé avec les décisions prises en conversation. En cas de doute,
relire la section 12 (Questions ouvertes) avant de scaffolder du code.*
