# Chart Helm `collector`

Un seul chart, une valeur par environnement. Déployer sur dev/uat/prod ne change **aucun template**,
uniquement le fichier `values-<env>.yaml` et le tag d'image (`--set global.imageTag=...`).

Ce chart ne contient que **l'application**. Le monitoring (`infra/prometheus`, `infra/kube-state-metrics`, `infra/grafana`,
`infra/headlamp`) et les DAGs Airflow (`infra/airflow`) ont chacun leur dossier, déployés en parallèle par `pipeline.yml`.

## Prérequis sur le cluster K3s (à faire une fois, hors chart)

1. **Traefik** : déjà fourni par défaut par k3s (`--disable traefik` NON utilisé à l'installation).
2. **cert-manager** avec un `ClusterIssuer` nommé `letsencrypt` (Let's Encrypt via challenge HTTP01 ou
   DNS01 selon le provider DNS), requis par `templates/ingressroute.yaml`.
3. **Infisical Secrets Operator** installé au niveau cluster, requis par `templates/infisical-secret.yaml`.
   Voir https://infisical.com/docs/integrations/platforms/kubernetes (à revérifier, l'opérateur évolue vite).
4. Une Machine Identity Infisical (Universal Auth) existante, avec son `clientId`/`clientSecret` : le
   Secret K8s `infisical-machine-identity` qui authentifie l'opérateur dans chaque namespace est
   provisionné **automatiquement à chaque déploiement Helm** par `templates/infisical-machine-identity.yaml`,
   alimenté par `pipeline.yml` via `--set-string infisical.machineIdentity.clientId/clientSecret` depuis
   les GitHub Secrets `INFISICAL_CLIENT_ID`/`INFISICAL_CLIENT_SECRET` : plus de `kubectl create
   secret` manuel, et changer de serveur (nouveau `KUBE_CONFIG_B64`) n'exige aucune étape
   supplémentaire : le prochain déploiement recrée tout.

## Clés attendues dans Infisical (environnement dev/uat/prod)

Toutes synchronisées automatiquement vers le Secret K8s `collector-secrets` par l'opérateur Infisical :

**Un SQL Server par environnement, un utilisateur par service** ([ADR 0032](../../../docs/adr/0032-sql-server-unique-par-environnement.md)) :
le chart crée les bases, les utilisateurs et les chaînes de connexion. Il n'y a que des mots de passe à saisir.
Chaque pod ne reçoit que les clés listées dans `services.<nom>.secrets` (`values.yaml`) : **ajouter une clé dans
Infisical ne suffit pas, il faut aussi l'ajouter à cette liste.**

Générer un mot de passe SQL, sans caractère spécial de chaîne de connexion : `echo "Db_$(openssl rand -hex 16)"'!A1'`.

| Clé | Utilisée par |
|---|---|
| `Jwt__SigningKey` | Identity, Catalog, Chat, Notification (vérification JWT) |
| `MSSQL_SA_PASSWORD` | Pod `collector-sql` seulement : administrateur, sert à créer bases et utilisateurs |
| `MSSQL_PASSWORD__identity` | Utilisateur `collector_identity`, limité à la base `identity` (Identity.Api) |
| `MSSQL_PASSWORD__catalog` | Utilisateur `collector_catalog`, limité à la base `catalog` (Catalog.Api) |
| `MSSQL_PASSWORD__chat` | Utilisateur `collector_chat`, limité à la base `chat` (Chat.Api) |
| `MSSQL_PASSWORD__notification` | Utilisateur `collector_notification`, limité à la base `notification` (Notification.Api) |
| `MSSQL_PASSWORD__moderation` | Utilisateur `collector_moderation`, limité à la base `moderation` (Moderation.Api) |
| `RabbitMq__UserName` / `RabbitMq__Password` | RabbitMQ (StatefulSet) + tous les services consommateurs |
| `Stripe__SecretKey` | Catalog (paiements et comptes vendeurs), `sk_test_...` en dev/uat. Absente, ou clé publiable absente = paiement désactivé (réponse 503), le service démarre quand même. **Connect doit être activé** sur le compte Stripe |
| `Stripe__PublishableKey` | Catalog, qui la transmet au navigateur (champs carte, jetons du vendeur), `pk_test_...` en dev/uat. Du **même compte Stripe** que `Stripe__SecretKey`. Publique par nature, rangée ici pour rester à côté de l'autre clé |
| `Maintenance__ApiKey` | Identity, Catalog, Chat, Notification, Moderation (endpoints `/internal/*` appelés par Airflow, dont la sauvegarde quotidienne, **et**, pour Identity, par Notification via `SmtpEmailSender` pour résoudre un email, et pour Catalog, par Moderation pour contrôler les photos) : une valeur par environnement, identique à la Variable Airflow `collector_<env>_maintenance_key`. Absente = endpoints désactivés (404 ou 503) |
| `Smtp__Host` / `Smtp__Port` / `Smtp__User` / `Smtp__Password` / `Smtp__From` | Notification (`SmtpEmailSender`), SMTP OVH. Absente (`Smtp__Host` vide) = retombe sur `LoggingEmailSender` (log uniquement), même pattern que Stripe/Omnia |
| `Stripe__WebhookSecret` | Catalog (vérification de la signature des webhooks), `whsec_...` du endpoint `https://<domaine>/api/catalog/webhooks/stripe` créé dans le dashboard Stripe. **Un endpoint (donc un `whsec_`) par environnement** : chaque scope Infisical porte le sien |
| `Admin__Emails` | Identity, emails des comptes administrateurs (back-office), séparés par `,` ou `;`. La liste fait foi : le rôle est recalculé à chaque connexion ou renouvellement de jeton, et n'est accordé qu'une fois l'email **confirmé** (lien reçu par mail, donc SMTP requis). Retirer un email retire le rôle à la connexion suivante. Absente = aucun admin |
| `Omnia__ProjectId` | Les 5 services, **même valeur dans les 3 environnements** (GUID du projet "Collector" enregistré sur omnia-monitoring.com) |
| `Omnia__Version` / `Omnia__Secret` | Les 5 services, **paire cohérente et DIFFÉRENTE par environnement** (rotation de clé Omnia : chaque version de secret a son propre numéro de version, envoyé dans `X-Key-Version` et inclus dans la signature HMAC). Ex. dev en v5 avec le secret v5, prod en v3 avec le secret v3, mélanger la version d'un environnement avec le secret d'un autre fait rejeter la signature côté Omnia. Absentes = `IOmniaClient` ne fait rien silencieusement (pas d'exception, pas de blocage) |

**Route REST de Chat** : `services.chat.ingress.apiPrefix: /api/chat` ajoute une seconde route Traefik (préfixe retiré par le middleware `collector-strip-chat-api`) à côté du hub SignalR `/hubs/chat` : historique des conversations et back-office de modération (`/admin/messages`). Tout service peut déclarer un `apiPrefix` de la même façon.

**`KUBE_CONFIG_B64`, `INFISICAL_CLIENT_ID` et `INFISICAL_CLIENT_SECRET` ne sont volontairement PAS
dans cette liste** : ce sont des secrets d'infra CI/CD, pas des secrets applicatifs, même cluster
physique pour les 3 environnements, donc une seule valeur de chaque, en secrets de **repo** GitHub
(`Settings > Secrets and variables > Actions > Repository secrets`), lus directement par `pipeline.yml`.
Le pipeline CI/CD ne lit jamais les secrets applicatifs d'Infisical ; il se contente de
provisionner le Secret K8s qui permet à l'opérateur Infisical (dans le cluster) de les récupérer
lui-même (voir `templates/infisical-machine-identity.yaml`).

## Déploiement manuel (hors CI, pour test local)

```bash
helm upgrade --install collector infra/helm/collector \
  -f infra/helm/collector/values-dev.yaml \
  --namespace collector-dev --create-namespace \
  --set global.imageTag=latest \
  --set-string infisical.machineIdentity.clientId=<...> \
  --set-string infisical.machineIdentity.clientSecret=<...> \
  --kubeconfig <chemin-vers-kubeconfig>
```

## Validation sans cluster

```bash
helm lint infra/helm/collector -f infra/helm/collector/values-dev.yaml
helm template collector infra/helm/collector -f infra/helm/collector/values-dev.yaml --namespace collector-dev
```


## Monitoring (quatre charts séparés)

Prometheus, kube-state-metrics, Grafana et Headlamp ont chacun leur dossier et leur chart Helm, déployés par 4 jobs séparés
(`deploy-prometheus`, `deploy-kube-state-metrics`, `deploy-grafana`, `deploy-headlamp`) de `pipeline.yml` (en parallèle de
deploy-dev/uat/prod, mêmes conditions de déclenchement : push `develop` -> dev, push `master` -> uat, release publiée ->
production avec approbation reviewer) à **chaque push/release** (comme l'application) : modifier `infra/prometheus/files/prometheus.yml`
ou un dashboard de `infra/grafana/dashboards/` puis pousser suffit, le pod redémarre seul. Une seule stack, namespace
`collector-monitoring`, qui surveille les 3 environnements.

Prérequis manuels (une fois) :
- DNS `grafana.collector.romainmurier.com` et `headlamp.collector.romainmurier.com` (A -> IP du serveur, modifiables via `host` dans `infra/grafana/values.yaml` et `infra/headlamp/values.yaml`) ; chaque chart crée son certificat Let's Encrypt, sa route HTTPS Traefik et la redirection HTTP -> HTTPS ;
- dans **Infisical** (même projet que l'application, environnement `prod`, dossier `/monitoring`) : `GRAFANA_ADMIN_PASSWORD`
  (obligatoire) et `GRAFANA_ADMIN_USER` (optionnel, défaut `admin`). Sans la première, le pod Grafana reste en attente du Secret ;
- la Machine Identity Infisical doit avoir accès à ce dossier (ce sont les mêmes `INFISICAL_CLIENT_ID/SECRET` que l'application).
- Headlamp (interface Kubernetes en lecture seule, `infra/headlamp`) : connexion avec un jeton
  `view` (aucun droit d'écriture, pas d'accès aux Secrets) :
  `kubectl -n collector-monitoring get secret headlamp-viewer-token -o jsonpath='{.data.token}' | base64 -d`.
  Pour restreindre l'accès à ton IP : `allowedCidrs` dans `infra/headlamp/values.yaml` (Traefik v3).

La stack de monitoring comporte quatre charts, tous déployés par le même job : `infra/prometheus`, `infra/kube-state-metrics`
(état des pods, des réplicas et du HPA), `infra/grafana` (dashboards « vue d'ensemble » et « Scalabilité ») et `infra/headlamp`.
Prometheus scrape aussi cAdvisor (CPU/mémoire réels des conteneurs) et accepte le `remote-write` de k6 (voir `load-tests/README.md`).

Les services exposent `/metrics` sur le port `9090` (jamais routé par Traefik) ; Prometheus les
découvre via les annotations `prometheus.io/*` des pods. RabbitMQ est scrapé sur son plugin natif (port 15692).
