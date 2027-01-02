# Plan de remédiation

Limites assumées du POC Collector.shop, avec leur impact, leur priorité et la piste de correction.
Source : section « Limites connues / dette assumée » du [README](../README.md) (au 2027-01-01) et
`infra/helm/collector/values-dev.yaml`. Une limite ajoutée au README doit aussi être ajoutée ici.

**Priorités**

- **P1** : à corriger avant une vraie mise en production.
- **P2** : à traiter à la prochaine itération.
- **P3** : amélioration, sans risque immédiat.

## Synthèse

| N° | Limite | Impact | Priorité | Piste |
|---|---|---|---|---|
| L1 | Pas de remboursement ni de litige | Une vente annulée ou contestée se règle à la main dans le tableau de bord Stripe. Le vendeur n'est payé qu'après la réception : avant, il suffit de rembourser l'acheteur ; après, il faut aussi reprendre l'argent au vendeur | P1 | Gérer `charge.refunded` et `charge.dispute.*` par webhook ; reprendre le versement au vendeur (`transfer reversal`) s'il a eu lieu |
| L2 | Pas d'outbox transactionnelle | Toute publication faite après le commit est perdue si RabbitMQ est absent. Commande payée : acheteur et vendeur ne sont pas notifiés, sans relance (le webhook rejoué est idempotent et ne republie pas). Article soumis : il reste en attente de contrôle. Inscription : l'email de confirmation ne part pas. Échec de publication constaté au scénario S5 de l'[expérimentation](experimentation.md) | P1 | Table outbox écrite dans la même transaction que la commande, publiée par une tâche de fond avec reprise |
| L3 | Pas de remboursement automatique d'un paiement arrivé trop tard | Deux paiements du même objet sont empêchés par la base. Il reste un cas rare : un paiement qui aboutit sur une commande déjà annulée ou un article retiré se rembourse à la main, après une alerte dans Omnia | P2 | Remboursement automatique à la réception du webhook, en s'appuyant sur L1 |
| L4 | CSP avec `'unsafe-inline'` sur `script-src` | Une injection de script inline n'est plus bloquée par la CSP : la protection XSS repose sur l'échappement de React seul | P1 | Nonce par requête généré dans le middleware Next.js et transmis aux scripts d'hydratation, puis retrait de `'unsafe-inline'` |
| L5 | Schéma créé par `EnsureCreated` et SQL idempotent | Chaque évolution de schéma sur une base déployée demande un script manuel (`<Service>SchemaUpgrades`), sans historique ni retour arrière | P2 | Migrations EF Core par service, appliquées au démarrage ou par un job Helm avant le déploiement |
| L6 | Prometheus sans persistance, alerting limité | Un redémarrage du pod efface l'historique (rétention 2 j en `emptyDir`) ; seule une règle Grafana (redémarrages de pods fréquents) alerte, relayée vers Omnia : une hausse de latence ou du taux d'erreur n'alerte personne | P2 | Volume persistant, puis règles Grafana sur le p95 et le taux d'erreur, relayées vers Omnia comme l'existante (pas d'Alertmanager, décision du README §4 « Stack de monitoring ») |
| L7 | JWT d'accès non révocable avant expiration (15 min) | Un compte suspendu peut encore publier un article ou écrire dans le chat pendant 15 min ; une connexion SignalR ouverte reste active | P2 | Catalog et Chat tiennent la liste des comptes suspendus via `UserSuspendedEvent`, refusent leurs actions et ferment les connexions SignalR |
| L8 | Ressources réduites (nœud partagé) et HPA de démo en dev | Les mesures de charge ne reflètent pas la capacité d'une production sur nœud dédié (détail ci-dessous) | P3 | Sur un nœud dédié, relever les `requests` de prod d'après des mesures k6 ; garder le réglage de démo en dev |
| L9 | Jetons d'accès et de rafraîchissement dans `localStorage` | Un script injecté lit les deux jetons et prend le compte. Aggravé par L4 | P1 | Jeton de rafraîchissement en cookie `HttpOnly`, `Secure`, `SameSite=Strict` ; jeton d'accès en mémoire seulement |
| L10 | Clé de signature JWT symétrique, partagée par les quatre services qui vérifient les jetons | Un de ces services compromis peut fabriquer un jeton admin | P1 | Signature asymétrique : clé privée dans Identity seul, clé publique ailleurs |
| L11 | Une seule instance SQL Server par environnement | Sa panne arrête tous les services de l'environnement ; une requête lourde ralentit les autres | P2 | Choix assumé pour un seul serveur ([ADR 0032](adr/0032-sql-server-unique-par-environnement.md)) ; en production, offre managée ou groupe de disponibilité |
| L12 | Sauvegarde quotidienne seulement | **Corrigé le 2027-01-02** ([ADR 0038](adr/0038-sauvegarde-quotidienne.md)). Reste : jusqu'à 24 h de données perdues, copies non chiffrées | P3 | Copies plus fréquentes et chiffrées |
| L13 | Pas de `securityContext` sur les pods applicatifs | L'image tourne déjà sans root (`USER appuser`), mais Kubernetes ne l'impose pas et le système de fichiers reste modifiable | P2 | `runAsNonRoot`, `allowPrivilegeEscalation: false`, `readOnlyRootFilesystem: true`, comme pour kube-state-metrics |

## Risques de sécurité : cotation et ordre de traitement

Criticité = probabilité × impact, chacun de 1 (faible) à 3 (fort). La cotation est un jugement du Lead Dev
fondé sur le code et les résultats ci-dessous ; aucun test d'intrusion n'a été mené.

| Ordre | Risque | Probabilité | Impact | Criticité | Pourquoi |
|---|---|---|---|---|---|
| 1 | L4 + L9, XSS et vol de jetons | 2 | 3 | **6** | Les deux se combinent : un script injecté n'est pas bloqué et trouve les jetons |
| 2 | L2, événement perdu si le broker est absent | 2 | 2 | **4** | Redémarrage du broker mesuré à environ 27 s |
| 3 | L11, SQL Server unique | 2 | 2 | **4** | Un redémarrage coupe tout l'environnement, sans perte de données |
| 4 | L10, clé JWT partagée | 1 | 3 | **3** | Demande de compromettre un service ; le frontend, le plus exposé, n'a plus la clé |
| 5 | L7, JWT non révocable | 1 | 2 | **2** | Fenêtre limitée à 15 min |
| 6 | L13, pas de `securityContext` | 1 | 2 | **2** | Conteneurs déjà sans root |

**Risques corrigés le 2026-12-27**

| Risque | Criticité avant | Correction |
|---|---|---|
| Tous les secrets injectés dans tous les pods, frontend compris | 2 × 3 = **6** | Chaque pod ne reçoit que ses clés ; le frontend, aucune |
| Services connectés à SQL Server avec `sa` | 1 × 3 = **3** | Un utilisateur par service, limité à sa base |

**Autres corrections depuis**

| Risque | Correction |
|---|---|
| Deux paiements du même objet | Un index unique n'autorise qu'une commande en attente ou payée par article (L3, réduite) |
| Article changé après son contrôle | Un nouveau texte ou de nouvelles photos repassent par le contrôle automatique |
| Texte d'un article refusé lisible par tous | Réservé à son vendeur |
| Aucune sauvegarde des bases (L12, 2 × 3 = **6**) | Copie quotidienne par Airflow sur un autre serveur, 31 jours gardés, restauration testée ([ADR 0038](adr/0038-sauvegarde-quotidienne.md)) |
| Aucun moyen de copier ou d'effacer ses données (RGPD) | Export et suppression par la personne ([ADR 0034](adr/0034-donnees-personnelles.md)) |

**Ce que disent les tests et les scans**

| Source | Résultat | Conséquence |
|---|---|---|
| CI du 2027-01-01 (`69b6b5f`) : NuGet, npm, Trivy | 0 vulnérabilité High ou Critical | Les dépendances ne sont pas le risque principal : la priorité va à la conception et à la configuration |
| `npm audit` du 2027-01-01 | 1 vulnérabilité modérée (`semver`, GHSA-rfgr-cjwv-66j6), la même que le 2026-12-26 | Sous le seuil bloquant, suivie par Dependabot |
| SonarQube du 2027-01-01 | 0 vulnérabilité, 0 bug, couverture 89,1 %, 14 défauts graves | Défauts graves corrigés, et bloquants dans le pipeline. L'analyse statique ne voit ni les secrets trop partagés ni L12 : revue d'architecture nécessaire |
| Expérimentation RabbitMQ du 2026-12-27 | Frontend refusé par le broker ; publication en échec si le broker est absent | NetworkPolicy confirmée ; L2 confirmée |
| Test de charge k6 du 2027-01-01, 50 visiteurs sur dev | Premier passage : p95 de 194 ms, 0 erreur sur 34 984 requêtes, réponse la plus lente 2,8 s. Second, après le réglage du CPU : 468 ms, 0 erreur sur 28 085, 4,4 s | Objectif tenu deux fois, mais avec peu de marge au second : cause à analyser |

**Déjà en place** : TLS, jetons courts avec rotation et détection de rejeu, limitation de débit sur `/auth/*`,
webhooks Stripe signés, NetworkPolicies, conteneurs sans root, scans bloquants et SBOM (README, section 8).

## L8 : Pourquoi les ressources sont réduites, et ce qui est propre à dev

Dev, uat et prod partagent un seul nœud K3s. Les valeurs ont été réglées sur l'ancien serveur (4 cœurs, partagé
avec d'autres charges), quitté le 2026-12-30, puis gardées. Le scheduler pose un pod selon la somme des `requests` de toute la machine, pas selon l'usage réel.
Avec les valeurs d'origine (100m par service), dev et uat réservaient environ 3,9 cœurs pour environ
0,1 cœur réellement utilisé, et des pods SQL Server d'uat ne pouvaient plus être placés
(`FailedScheduling: Insufficient cpu`) alors que le nœud n'était utilisé qu'à 52 % ; prod seule
réservait 1,9 cœur.

- **`requests` CPU à 50m dans les trois environnements**, sauf Catalog en dev (`values.yaml`, repris par `values-prod.yaml`) :
  c'est la contrainte du nœud partagé, pas un réglage de démo. Sur un nœud dédié à la production,
  ces `requests` seraient relevées d'après des mesures k6.
- **Propre à dev** (`values-dev.yaml`) : Catalog est le seul service autoscalé, avec un HPA de 1 à
  3 pods au-delà de 70 % de ses `requests`, et une limite de mémoire plus basse (384 Mi) que la base.
- **Corrigé le 2027-01-01** : à 50m, le test k6 à 50 visiteurs montrait chaque pod de Catalog à 200 ou 300 % de son
  `requests`, donc un HPA bloqué à son maximum. Le `requests` de Catalog en dev passe à 250m, égal à sa
  limite : 100 % veut dire que le pod utilise tout le CPU qui lui est alloué.
- **Conséquence** : un seuil de déclenchement ou une latence mesurés en dev ne valent pas pour une
  production sur un nœud dédié.
