---
title: 'Plan de remédiation des limites connues'
type: chore
ticket: '2'
created: '2026-12-12'
status: built
baseline_revision: '2b3cb1c4a643a0a5f7035f8ef2206a82e9b84c14'
route: oneshot
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - README.md
  - infra/helm/collector/values-dev.yaml
  - _bmad-output/initiative-soutenance-janvier/tickets/epic-dossier-soutenance/tickets/story-le-plan-de-remediation-couvre-chaque-limite-connue.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** E03-REQ-04, E03-REQ-05, E03-REQ-06, E03-REQ-07

**Problem:** Les 7 limites assumées du POC ne sont qu'une liste dans le README, sans impact, priorité ni piste, et les ressources réduites de dev ne sont justifiées que dans un commentaire Helm.

**Approach:** `docs/plan-remediation.md` reprend chaque puce de « Limites connues / dette assumée » et les ressources réduites en dev dans un tableau impact / priorité (P1, P2, P3, décision du 2026-12-12) / piste ; le README y renvoie et l'étape 3 de §12.1 est cochée.

</frozen-after-approval>

## Implementation Notes

Route oneshot : un document et deux lignes du README, sans code (moins de 100 lignes).

## Verification

**Commands:**
- `grep -c '^| L' docs/plan-remediation.md` -- expected: 8 (7 limites + ressources dev)
- `grep -c $'\\r' docs/plan-remediation.md` -- expected: 0

## Review Triage Log

Passe 1 (quick) : 2 medium, 3 low.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | L8 présente les `requests` 50m comme propres à dev alors que uat et prod les ont aussi | medium | patch | `values.yaml` (base) et `values-prod.yaml` posent 50m ; seuls l'HPA et les `limits` de Catalog sont propres à dev. L8 réécrit. |
| 2 | L8 oublie que prod partage le nœud | low | patch | Commentaire de `values-prod.yaml` (1,9 cœur réservé par prod) ; ajouté. |
| 3 | L6 propose Alertmanager, écarté par le README §4 « Stack de monitoring » | medium | patch | Proposer de rouvrir une décision du §4 est interdit sans question ; piste ramenée aux règles Grafana relayées vers Omnia. |
| 4 | L6 dit qu'aucune dégradation n'alerte | low | patch | Une règle Grafana (redémarrages fréquents) est relayée vers Omnia ; impact précisé (latence et taux d'erreur sans alerte). |
| 5 | README §12.1 étape 3 dit `requests` réduits en dev uniquement | low | patch | Même erreur que le point 1, désormais citée par le plan ; formulation corrigée. |
