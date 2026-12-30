# Expérimentation : RabbitMQ sur Kubernetes

Phase 2 des consignes, critère 1 de la grille. Décision concernée : [ADR 0005](adr/0005-message-broker-rabbitmq.md).

**Résultat : RabbitMQ est adopté.** Aucun événement publié n'a été perdu quand un consumer s'arrête ou quand le
broker redémarre. Une limite reste à corriger : si le broker est absent au moment de publier, l'événement est perdu.

## Question posée

Un article soumis traverse Catalog, Moderation et Notification. Si un événement se perd, l'article reste bloqué
sans que personne ne le voie. RabbitMQ, déployé dans Kubernetes, tient-il quand un pod s'arrête ?

| Critère d'adoption | Seuil |
|---|---|
| Événements perdus, consumer arrêté ou broker redémarré | 0 |
| Reconnexion après un redémarrage | Sans redémarrer les services |
| Message impossible à traiter | Abandonné après 5 tentatives, sans boucle |
| Accès au broker | Réservé aux services, refusé au frontend |

## Environnement de test

| Élément | Valeur |
|---|---|
| Date | 2026-12-27, deux passes |
| Machine | Portable, Intel Core i7-12650H, 7,6 Go de RAM pour WSL 2 |
| Cluster | K3s v1.34.3, un nœud, namespace `collector-lab` |
| Broker | Image `rabbitmq:4-management` (RabbitMQ 4.4.2), un pod, volume persistant de 2 Go |
| Manifestes | Ceux du chart réel : `rabbitmq.yaml` et `networkpolicies.yaml`, avec `values-dev.yaml` |
| Code testé | `RabbitMqEventBus` et `RabbitMqConsumer` de `src/shared/Collector.Messaging`, client 7.3.0 |
| Banc d'essai | `infra/lab/BrokerLab`, lancé depuis le nœud |

Le banc remplace Catalog et Moderation : il teste la messagerie réelle, mais ni les bases SQL Server ni les API.
Le parcours complet est couvert par les tests d'acceptation de la CI.

## Reproduire

Prérequis : un K3s local, `kubectl`, `helm`, `openssl` et le SDK .NET 10. Compter environ 2 minutes.

```bash
LAB_SCOPE=broker infra/lab/up.sh          # déploie le broker et les règles réseau
infra/lab/broker-experiment.sh            # joue les six scénarios
kubectl delete namespace collector-lab    # supprime le labo
```

`up.sh` refuse de viser un autre cluster que celui de la machine. Les secrets sont tirés au hasard.

## Résultats

| Scénario | Action | Passe 1 | Passe 2 | Verdict |
|---|---|---|---|---|
| **S1** Nominal | 1000 événements en rafale | 0 perdu, p95 221 ms | 0 perdu, p95 245 ms | Conforme |
| **S2** Consumer arrêté | 500 événements publiés sans consumer, puis reprise | 500 retenus, 0 perdu, rattrapage en 208 ms | 500 retenus, 0 perdu, 206 ms | Conforme |
| **S3** Broker recréé | Pod recréé avec 500 messages en file | 500 conservés, 0 perdu, 27,0 s d'arrêt | 500 conservés, 0 perdu, 28,0 s d'arrêt | Conforme |
| **S4** Message empoisonné | Traitement toujours en erreur | 5 tentatives, file vide | Identique | Conforme |
| **S5** Broker absent | Publication, puis démarrage d'un consumer | `BrokerUnreachableException` dans les deux cas | Identique | **Limite** |
| **S6** Isolation réseau | Connexions depuis des pods étiquetés | `catalog` accepté, `frontend` refusé, port 15672 refusé | Identique | Conforme |

La latence de S1 inclut l'attente en file d'une rafale : ce n'est pas la latence d'un événement isolé.
Dans S3, le bus et un consumer restés ouverts se sont reconnectés seuls.

## Interactions vérifiées

- **RabbitMQ et le stockage Kubernetes** : files durables, messages persistants et volume du StatefulSet
  conservent les messages quand le pod est recréé.
- **RabbitMQ et le client .NET** : la reconnexion automatique suffit, sans redémarrage du service.
- **RabbitMQ et les NetworkPolicies** : K3s applique bien les règles du chart.

## Difficultés rencontrées

| Difficulté | Cause | Solution |
|---|---|---|
| Boucle infinie sur un message en erreur, logs saturés (2026-10-24) | `BasicNack` avec remise en file, sans plafond | Compteur dans un en-tête, abandon à la 5ᵉ tentative ; confirmé par S4 |
| Pods non planifiés sur le serveur | Somme des `requests` CPU trop élevée | `requests` abaissées à 50m ([plan de remédiation](plan-remediation.md), L8) |
| Images locales corrompues, pods en échec | Arrêt brutal de WSL pendant le téléchargement, disque Windows presque plein | Essai limité au broker, dont l'image était saine |

## Limites

- **Publication sans broker (S5)** : l'événement est perdu, car le service écrit en base avant de publier. Un article
  soumis pendant l'arrêt reste en attente de contrôle. Correction prévue : une table outbox (L2, priorité P1).
- **Démarrage sans broker (S5)** : l'erreur termine le consumer. Par défaut, .NET arrête alors le service et
  Kubernetes le relance jusqu'au retour du broker.
- **Pas de confirmation de publication** : le bus n'attend pas l'accusé du broker. Un arrêt brutal pendant l'envoi
  peut perdre un message ; seul l'arrêt propre a été testé.
- **Un seul broker** : environ 27 s d'indisponibilité à chaque redémarrage. Un cluster de trois nœuds avec files
  quorum l'éviterait, pour trois fois plus de mémoire.
- **Message abandonné** : il est supprimé de la file. Il en reste une trace dans Omnia, mais pas de file de rebut.
- **Isolation des bases SQL Server** : non testée ici, faute d'instance SQL dans le labo ; les droits par service le sont par les tests d'acceptation.
- **Portée des mesures** : ces durées valent pour ce portable, pas pour le serveur.

## Décision

Les quatre critères d'adoption sont atteints : RabbitMQ est conservé. L'outbox (L2) est la condition d'une mise en
production, car elle couvre le seul cas de perte observé.
