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
refined: true
risk: low
---

# Le jury dispose d'un dossier technique lisible

## Description

Rédiger dans docs/ les ADR tirés du tableau du README §4, un plan de remédiation formel à partir des « Limites connues », et la justification des limites de ressources réduites en dev (HPA, demandes CPU).

## Outcome

Le jury trouve chaque décision, chaque limite et son plan d'action dans un document daté et relié au code.

## Requirements

- **E03-REQ-01 — Un ADR par décision:** Le dossier shall contenir dans `docs/adr/` un ADR daté pour chaque ligne du tableau du README §4.
- **E03-REQ-02 — Format ADR:** Chaque ADR shall présenter les sections Contexte, Décision et Conséquences.
- **E03-REQ-03 — Décision remplacée:** IF une ligne plus récente du README §4 remplace une décision, THEN l'ADR remplacé shall porter le statut « Remplacé » et lier son remplaçant.
- **E03-REQ-04 — Une ligne par limite:** `docs/plan-remediation.md` shall contenir une ligne pour chaque puce de « Limites connues / dette assumée » du README.
- **E03-REQ-05 — Contenu d'une ligne:** Chaque ligne du plan de remédiation shall indiquer l'impact, la priorité et la piste de correction.
- **E03-REQ-06 — Ressources dev réduites:** Le plan de remédiation shall justifier les demandes CPU et l'HPA réduits en dev.
- **E03-REQ-07 — Liens README:** Le README shall renvoyer vers `docs/adr/` et `docs/plan-remediation.md`.

## Invariants

_Aucun invariant propre._

## Done when

- docs/adr/ contient un ADR par décision du README §4, au format Contexte / Décision / Conséquences.
- docs/plan-remediation.md couvre chaque limite connue avec priorité et piste.
- Le README renvoie vers ces documents.

## References

- parent — _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md, section Capabilities
- readme — README.md, section 4 Décisions d'architecture actées
- readme — README.md, section Limites connues / dette assumée

## Notes

- Decision: 2026-12-12 — pas de `prd-epic` : l'initiative, le README §4 et les « Limites connues » règlent tout le contenu.
- Decision: 2026-12-12 — priorités du plan de remédiation sur l'échelle P1 (avant mise en production réelle), P2 (prochaine itération), P3 (amélioration).
