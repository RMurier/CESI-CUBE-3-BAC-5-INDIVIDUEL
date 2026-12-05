---
type: epic
title: "Le jury dispose d'un dossier technique lisible"
parent: initiative-soutenance-janvier
covers: [CAP-3]
okrs: []
invariants: []
sources:
  - _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md
companions: []
after: []
refined: false
risk: low
---

# Le jury dispose d'un dossier technique lisible

## Description

Rédiger dans docs/ les ADR tirés du tableau du README §4, un plan de remédiation formel à partir des « Limites connues », et la justification des limites de ressources réduites en dev (HPA, demandes CPU).

## Outcome

Le jury trouve chaque décision, chaque limite et son plan d'action dans un document daté et relié au code.

## Invariants

_Aucun invariant propre._

## Done when

- docs/adr/ contient un ADR par décision du README §4, au format Contexte / Décision / Conséquences.
- docs/plan-remediation.md couvre chaque limite connue avec priorité et piste.
- Le README renvoie vers ces documents.

## References

- parent — _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md, section Capabilities
