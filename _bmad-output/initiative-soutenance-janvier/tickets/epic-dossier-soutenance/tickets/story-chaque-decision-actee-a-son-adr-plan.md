---
title: 'ADR des décisions actées du README §4'
type: chore
ticket: '1'
created: '2026-12-12'
status: built
baseline_revision: '2b3cb1c4a643a0a5f7035f8ef2206a82e9b84c14'
route: full
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - README.md
  - _bmad-output/initiative-soutenance-janvier/tickets/epic-dossier-soutenance/tickets/story-chaque-decision-actee-a-son-adr.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** E03-REQ-01, E03-REQ-02, E03-REQ-03, E03-REQ-07

**Problem:** Les 31 décisions actées ne vivent que comme lignes d'un tableau du README §4 : le jury n'y lit ni le contexte qui les a motivées ni leurs conséquences.

**Approach:** Un ADR par ligne du tableau dans `docs/adr/` (format Nygard, en français), un index `docs/adr/README.md`, et un lien vers cet index depuis le README §4.

## Boundaries & Constraints

**Always:** une ligne du tableau = un ADR, dans l'ordre du tableau, numéroté `0001` à `0031`, nommé `NNNN-titre-court.md` (décision utilisateur du 2026-12-12) ; chaque ADR a un statut, une date (celle de la ligne), et les sections Contexte, Décision, Conséquences ; le contenu se tire du README (tableau, sections 5 à 12, journal §13) et du code, jamais inventé.

**Never:** modifier le tableau du README §4 (seul un lien vers l'index s'ajoute sous son titre) ; toucher aux documents sources à la racine (`*.pdf`, `Grille_eval_*.xlsx`) ; remettre en cause une décision dans un ADR.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-01 | Couverture | 31 lignes au tableau | 31 fichiers `docs/adr/00NN-*.md`, date de la ligne dans chacun | — |
| E03-REQ-02 | Format | Chaque ADR | Titres `## Contexte`, `## Décision`, `## Conséquences` présents | — |
| E03-REQ-03 | Décision remplacée | Ligne « Stratégie de branches » remplacée par « (révisée) » | Statut « Remplacé par 00NN » avec lien ; l'ADR révisé porte « Remplace 00NN » | — |
| E03-REQ-07 | Lien README | README §4 | Lien vers `docs/adr/README.md` | — |

</frozen-after-approval>

## Code Map

- `README.md` §4 (l. ~126-165) -- source : 31 lignes `Sujet | Décision | Date | Justification` ; contexte supplémentaire dans §5 (architecture), §7 (CI/CD), §8 (sécurité), §12.1 et §13 (journal des échanges).
- `docs/adr/0001-*.md` … `docs/adr/0031-*.md` (nouveaux) -- un par ligne, gabarit ci-dessous.
- `docs/adr/README.md` (nouveau) -- tableau `N° | Titre | Date | Statut` avec liens.
- `README.md` §4 -- une ligne sous le titre : « Détail de chaque décision : [docs/adr/](docs/adr/README.md). »

## Tasks & Acceptance

**Execution:**
- [x] `docs/adr/0001-*.md` à `docs/adr/0031-*.md` -- rédiger les 31 ADR depuis le tableau et le reste du README -- E03-REQ-01, 02, 03.
- [x] `docs/adr/README.md` -- index -- navigation du jury.
- [x] `README.md` -- lien sous le titre du §4 -- E03-REQ-07.

**Acceptance Criteria:**
- WHEN on compte les fichiers `docs/adr/0*.md`, leur nombre shall égaler le nombre de lignes du tableau du README §4.
- WHEN on ouvre un lien de l'index, il shall mener à un ADR existant.

## Implementation Notes

## Plan Change Log

## Review Triage Log

Passe 1 (quick) : 2 medium, 3 low, 1 false.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | 0009 : préfixes de routes faux (`/api/auth` au lieu de `/api/identity`, `/api/chat` absent) | low | patch | `values.yaml` l. 34 et 66 ; le diagramme du README est périmé. |
| 2 | 0005 : `UserSuspendedEvent` absent de la liste des événements | low | patch | Déclaré dans `IdentityEvents.cs`, publié par Identity, consommé par Catalog. |
| 3 | 0012 : justification inventée (support jusqu'à la soutenance) et antidatée | medium | patch | README : seulement « Dernière LTS disponible » ; date de soutenance fixée le 2026-12-04. Contraire à « jamais inventé ». |
| 4 | 0004 : raison inventée du rejet de Keycloak | medium | patch | README : « Choix utilisateur » seulement. |
| 5 | 0024 : `needs` incomplet (manque `scan-images`) | low | patch | `pipeline.yml` l. 638 à 745 : `needs: [build-and-push, scan-images]`. |
| 6 | Case ADR cochée dans le README §12.1 hors plan | false | rejeté | Ajoutée par l'orchestrateur à la fin de la story : la feuille de route suit l'état réel, sans effet sur le §4. |

## Design Notes

Gabarit (Nygard, en français, 15 à 40 lignes) :

```markdown
# 0003. Une instance SQL Server par service

- Statut : Accepté
- Date : 2026-10-11

## Contexte
## Décision
## Conséquences
```

## Verification

**Commands:**
- `ls docs/adr/0*.md | wc -l` -- expected: 31
- `for f in docs/adr/0*.md; do grep -q '^## Contexte' $f && grep -q '^## Décision' $f && grep -q '^## Conséquences' $f || echo $f; done` -- expected: aucune sortie
- `grep -c $'\r' docs/adr/*.md` -- expected: 0 partout (LF)
