---
id: 2
type: story
title: "Le plan de remédiation couvre chaque limite connue"
parent: epic-dossier-soutenance
covers: [E03-REQ-04, E03-REQ-05, E03-REQ-06, E03-REQ-07]
okrs: []
invariants: []
context:
  - README.md
  - infra/helm/collector/values-dev.yaml
after: []
refined: true
hitl: false
risk: low
---

# Le plan de remédiation couvre chaque limite connue

## Description

Le jury lit dans `docs/plan-remediation.md` chaque limite assumée du POC avec son impact, sa priorité et sa piste, y compris les ressources volontairement réduites en dev.

## Requirements

- **E03-REQ-04 — Une ligne par limite:** `docs/plan-remediation.md` shall contenir une ligne pour chaque puce de « Limites connues / dette assumée » du README.
- **E03-REQ-05 — Contenu d'une ligne:** Chaque ligne du plan de remédiation shall indiquer l'impact, la priorité et la piste de correction.
- **E03-REQ-06 — Ressources dev réduites:** Le plan de remédiation shall justifier les demandes CPU et l'HPA réduits en dev.
- **E03-REQ-07 — Lien README vers le plan:** La section « Limites connues / dette assumée » du README shall renvoyer vers `docs/plan-remediation.md`.

## Invariants & Boundaries

- Must not change: la liste « Limites connues / dette assumée » du README (le plan en dérive), les valeurs Helm de dev.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-04 | 7 puces de « Limites connues » au 2026-12-12 | 7 lignes de limite dans le plan, une par puce | Comptage |
| E03-REQ-05 | Chaque ligne | Impact, priorité (P1, P2 ou P3) et piste renseignés | Lecture du tableau |
| E03-REQ-06 | Ressources dev | Une ligne explique les `requests` CPU et l'HPA réduits de `values-dev.yaml` | Lecture |
| E03-REQ-07 | README, section Limites connues | Lien vers le plan qui s'ouvre | Clic sur le lien |

Verify: chaque puce de « Limites connues » du README se retrouve dans le plan avec une priorité et une piste.

## References

- parent — _bmad-output/initiative-soutenance-janvier/tickets/epic-dossier-soutenance/epic-dossier-soutenance.md, section Requirements
- readme — README.md, section Limites connues / dette assumée
- readme — README.md, section 12.1 Étape 3 — Scalabilité démontrable

## Notes

- Decision: 2026-12-12 — échelle de priorité P1 (avant une vraie mise en production), P2 (prochaine itération), P3 (amélioration) ; la case « Documenter dans le plan de remédiation que les limites dev sont réduites » du README §12.1 est cochée par cette story.
