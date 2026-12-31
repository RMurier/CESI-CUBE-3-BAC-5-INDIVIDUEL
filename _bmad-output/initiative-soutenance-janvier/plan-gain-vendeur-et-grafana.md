---
title: 'Gain du vendeur affiché et argent des ventes dans Grafana'
type: 'feature'
ticket: ''
created: '2026-12-31'
status: 'built'
baseline_revision: 'cd6831d'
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

**Problem:** Le vendeur ne sait pas combien il gagne avant de vendre. Le tableau de bord Stripe ne sait pas tracer séparément ce qui
est reversé, les frais de port et ce qui reste à Collector.

**Approach:** Afficher « Vous gagnez X » pendant la mise en vente, dans sa boutique, sur la page de l'article et dans le catalogue,
au vendeur seulement. Exposer la répartition de l'argent à Prometheus et la tracer dans un tableau de bord Grafana dédié.

</frozen-after-approval>

## Implementation Notes

- Taux de commission lu sur `GET /commission-rate` : une seule source, celle appliquée aux commandes.
- `collector_sales_euros{part}` est relu en base à chaque passage de Prometheus ; les parts font toujours le total.
- `Order.PaymentFee` garde les frais Stripe réels ; les commandes passées sont complétées au fil des ventes suivantes.

## Review Triage Log

- Corrigé (moyen) : une commande dont les frais sont introuvables bloquait toutes les autres ; délai de 5 s et une seule ancienne commande par appel.
- Corrigé (moyen) : une base lente faisait perdre toutes les métriques de Catalog ; lecture limitée à 3 s.
- Corrigé (moyen) : frais inconnus affichés comme nuls ; panneau « Ventes sans frais connus ».
- Corrigé (faible) : prix inférieur à la commission, rechargement en boucle possible si l'horloge du visiteur avance.
- Accepté : un remboursement manuel dans Stripe n'est pas déduit (écrit dans le tableau de bord).

## Verification

- Jest complet, `tsc`, ESLint et tests unitaires .NET verts ; requête SQL des métriques couverte en intégration (CI).
