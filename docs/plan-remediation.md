# Plan de remédiation

Limites assumées du POC Collector.shop, avec leur impact, leur priorité et la piste de correction.
Source : section « Limites connues / dette assumée » du [README](../README.md) (au 2026-12-12) et
`infra/helm/collector/values-dev.yaml`. Une limite ajoutée au README doit aussi être ajoutée ici.

**Priorités**

- **P1** : à corriger avant une vraie mise en production.
- **P2** : à traiter à la prochaine itération.
- **P3** : amélioration, sans risque immédiat.

## Synthèse

| N° | Limite | Impact | Priorité | Piste |
|---|---|---|---|---|
| L1 | Pas de remboursement ni de litige sur la commission Stripe Connect | Une vente annulée ou contestée se règle à la main dans le tableau de bord Stripe, commission comprise | P1 | Gérer `charge.refunded` et `charge.dispute.*` par webhook, avec un remboursement inverse de la commission (`refund_application_fee`) |
| L2 | Pas d'outbox transactionnelle | Si RabbitMQ refuse `OrderPaidEvent` après le commit, acheteur et vendeur ne sont pas notifiés, sans relance (le webhook rejoué est idempotent et ne republie pas) | P1 | Table outbox écrite dans la même transaction que la commande, publiée par une tâche de fond avec reprise |
| L3 | Pas de remboursement automatique en cas de double paiement | Seul le refus d'une 2ᵉ commande `Pending` de moins de 30 min empêche deux paiements du même objet ; au-delà, un double paiement se rembourse à la main | P2 | Remboursement automatique du second paiement à la réception du webhook, en s'appuyant sur L1 |
| L4 | CSP avec `'unsafe-inline'` sur `script-src` | Une injection de script inline n'est plus bloquée par la CSP : la protection XSS repose sur l'échappement de React seul | P1 | Nonce par requête généré dans le middleware Next.js et transmis aux scripts d'hydratation, puis retrait de `'unsafe-inline'` |
| L5 | Schéma créé par `EnsureCreated` et SQL idempotent | Chaque évolution de schéma sur une base déployée demande un script manuel (`CatalogSchemaUpgrades`, `IdentitySchemaUpgrades`), sans historique ni retour arrière | P2 | Migrations EF Core par service, appliquées au démarrage ou par un job Helm avant le déploiement |
| L6 | Prometheus sans persistance, alerting limité | Un redémarrage du pod efface l'historique (rétention 2 j en `emptyDir`) ; seule une règle Grafana (redémarrages de pods fréquents) alerte, relayée vers Omnia : une hausse de latence ou du taux d'erreur n'alerte personne | P2 | Volume persistant, puis règles Grafana sur le p95 et le taux d'erreur, relayées vers Omnia comme l'existante (pas d'Alertmanager, décision du README §4 « Stack de monitoring ») |
| L7 | JWT d'accès non révocable avant expiration (15 min) | Un compte suspendu peut encore publier un article ou écrire dans le chat pendant 15 min ; une connexion SignalR ouverte reste active | P2 | Catalog et Chat tiennent la liste des comptes suspendus via `UserSuspendedEvent`, refusent leurs actions et ferment les connexions SignalR |
| L8 | Ressources réduites (nœud partagé) et HPA de démo en dev | Les mesures de charge ne reflètent pas la capacité d'une production sur nœud dédié (détail ci-dessous) | P3 | Sur un nœud dédié, relever les `requests` de prod d'après des mesures k6 ; garder le réglage de démo en dev |

## L8 — Pourquoi les ressources sont réduites, et ce qui est propre à dev

Dev, uat et prod tournent sur le même nœud k3s (4 cœurs, partagé avec d'autres charges). Le
scheduler pose un pod selon la somme des `requests` de toute la machine, pas selon l'usage réel.
Avec les valeurs d'origine (100m par service), dev et uat réservaient environ 3,9 cœurs pour environ
0,1 cœur réellement utilisé, et des pods SQL Server d'uat ne pouvaient plus être placés
(`FailedScheduling: Insufficient cpu`) alors que le nœud n'était utilisé qu'à 52 % ; prod seule
réservait 1,9 cœur.

- **`requests` CPU à 50m dans les trois environnements** (`values.yaml`, repris par `values-prod.yaml`) :
  c'est la contrainte du nœud partagé, pas un réglage de démo. Sur un nœud dédié à la production,
  ces `requests` seraient relevées d'après des mesures k6.
- **Propre à dev** (`values-dev.yaml`) : Catalog est le seul service autoscalé, avec un HPA de 1 à
  3 pods au-delà de 70 % de ses `requests` (50m, soit environ 35m de CPU), et des `limits` plus bas
  (250m CPU, 384 Mi) que la base (500m, 512 Mi). La démo de montée en charge avec k6 devient visible
  (1 → 3 pods) sans saturer le serveur.
- **Conséquence** : un seuil de déclenchement ou une latence mesurés en dev ne valent pas pour une
  production sur un nœud dédié.
