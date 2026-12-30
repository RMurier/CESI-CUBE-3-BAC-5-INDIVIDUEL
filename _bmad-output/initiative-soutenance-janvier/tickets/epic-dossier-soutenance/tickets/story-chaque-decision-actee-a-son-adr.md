---
id: 1
type: story
title: "Chaque décision actée a son ADR"
parent: epic-dossier-soutenance
covers: [E03-REQ-01, E03-REQ-02, E03-REQ-03, E03-REQ-07]
okrs: []
invariants: []
context:
  - README.md
after: []
refined: true
hitl: false
risk: low
---

# Chaque décision actée a son ADR

## Description

Le jury lit chaque décision du README §4 sous forme d'ADR daté dans `docs/adr/`, avec son contexte et ses conséquences, et retrouve l'index depuis le README.

## Requirements

- **E03-REQ-01 — Un ADR par décision:** Le dossier shall contenir dans `docs/adr/` un ADR daté pour chaque ligne du tableau du README §4.
- **E03-REQ-02 — Format ADR:** Chaque ADR shall présenter les sections Contexte, Décision et Conséquences.
- **E03-REQ-03 — Décision remplacée:** IF une ligne plus récente du README §4 remplace une décision, THEN l'ADR remplacé shall porter le statut « Remplacé » et lier son remplaçant.
- **E03-REQ-07 — Lien README vers les ADR:** Le README §4 shall renvoyer vers l'index `docs/adr/README.md`.
- **Index des ADR:** `docs/adr/README.md` shall lister chaque ADR avec son numéro, son titre, sa date et son statut.

## Invariants & Boundaries

- Must not change: le tableau du README §4 lui-même (les ADR en dérivent, le tableau reste la référence), les documents sources à la racine (`*.pdf`, `Grille_eval_*.xlsx`).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-01 | Tableau du README §4 (31 lignes au 2026-12-12) | 31 fichiers ADR dans `docs/adr/`, chacun daté de la date de sa ligne | Comptage des fichiers et des lignes |
| E03-REQ-02 | Chaque ADR | Sections Contexte, Décision et Conséquences présentes | Recherche des trois titres dans chaque fichier |
| E03-REQ-03 | Ligne « Stratégie de branches » remplacée par « Stratégie de branches (révisée) » | ADR au statut Remplacé, lien vers l'ADR de la stratégie révisée | Lecture de l'ADR |
| E03-REQ-07 | README §4 | Lien vers `docs/adr/README.md` qui s'ouvre | Clic sur le lien depuis GitHub |

Verify: depuis le README sur GitHub, le jury ouvre l'index des ADR et y trouve une entrée par ligne du §4.

## References

- parent — _bmad-output/initiative-soutenance-janvier/tickets/epic-dossier-soutenance/epic-dossier-soutenance.md, section Requirements
- readme — README.md, section 4 Décisions d'architecture actées

## Notes

- Decision: 2026-12-12 — un fichier par ADR, nommé `NNNN-titre-court.md` (format Michael Nygard), numérotés dans l'ordre du tableau ; ADR rédigés en français.
