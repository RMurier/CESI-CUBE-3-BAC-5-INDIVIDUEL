# 0025. Interface locale de test de charge

- Statut : Accepté
- Date : 2026-10-20

## Contexte

Les scénarios k6 (voir [0015](0015-load-testing-k6.md)) se lancent en ligne de commande. En
soutenance, il faut une démo configurable sans ligne de commande, qui montre en même temps la
charge et la réaction du cluster.

## Décision

Un **serveur local Node sans dépendance** (`load-tests/ui`) lance k6 sur un ou plusieurs
environnements en parallèle, affiche les logs en direct, montre un panneau pods / HPA via `kubectl`
et envoie les métriques k6 à Prometheus (remote-write via port-forward).

## Conséquences

- Démo pilotable depuis un navigateur, sans saisir de commande.
- Aucune dépendance npm à installer ni à auditer ; seuls k6 et `kubectl` sont requis sur le poste.
- La charge envoyée à la prod est plafonnée et demande une confirmation.
- L'interface a été testée avec de faux `k6` et `kubectl` ; un premier vrai run reste à faire
  (section 12.1, mise en service).
