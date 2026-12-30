---
title: 'Un article porte de une à cinq photos'
type: feature
ticket: ''
created: '2026-12-27'
status: built
baseline_revision: '1a3a7f76719fd4f08cab8a9729dbc2100a855010'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - README.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Le contexte exige des photos sur chaque article ; `Article` n'en a pas.

**Approach:** Les photos partent avec la soumission, pour qu'aucune n'échappe au contrôle avant mise en ligne. Catalog les stocke dans sa base et les sert.

**Approbation :** demande de l'utilisateur du 2026-12-27 (« ajoute les photos toi même »).

## Boundaries & Constraints

**Always:** format vérifié sur les octets, pas sur le type déclaré ; catalogue servi sans charger les images ; bases existantes mises à niveau par SQL idempotent.

**Never:** nouveau composant d'infrastructure (stockage objet) ; modifier les contrats d'événements.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior |
|----|----------|--------------|---------------------------|
| P1 | Nominal | 1 à 5 photos JPEG, PNG ou WebP de 2 Mo au plus | 201, photos lisibles sur leur URL |
| P2 | Aucune photo, ou plus de 5 | liste vide, absente, 6 photos | 400 avec message |
| P3 | Faux format | texte ou SVG présenté comme image | 400 avec message |
| P4 | Trop lourd | plus de 2 Mo | 400 avec message |
| P5 | Article retiré | photo demandée | 404 |
| P6 | Article d'avant la mise à niveau | aucune photo | affiché sans image |
| P7 | Photo de téléphone | grande, avec position GPS | réduite et réencodée par le navigateur, sans métadonnées |

</frozen-after-approval>

## Tasks & Acceptance

- [x] `Catalog.Api` -- entités, validation, endpoints, mise à niveau du schéma, tests
- [x] `src/frontend/web` -- choix des photos, affichage au catalogue et sur la page article, tests
- [x] `Collector.Acceptance.Tests` -- photo dans la soumission
- [x] `docs/backlog.md`, `README.md` -- US9

## Plan Change Log

## Review Triage Log

| Constat | Verdict | Suite | Preuve |
|---|---|---|---|
| Photos en attente ou refusées servies publiquement | high | patch | Endpoint anonyme, identifiants exposés par GET /articles/{id}. Seuls Published et Sold sont servis désormais |
| Moderation ne regarde pas les photos | medium | defer | ArticleSubmittedEvent sans photo, contrats figés par le plan. Limite écrite au backlog (US2) |
| PUT price renvoie photos: [] | medium | patch | FindAsync sans Include. Corrigé, assertion ajoutée |
| Très gros envoi : 413 au lieu de 400 | low | rejet | Kestrel refuse bien la requête ; le frontend réduit les photos avant envoi |
| Photo retirée encore en cache 5 min | low | rejet | Compromis volontaire, commenté dans le code |
| Ordre des photos non maîtrisé par le vendeur | low | patch | Ordre du sélecteur de fichiers. Libellé et backlog ne le promettent plus |
| Types implicites dans le code nouveau | low | patch | Règle AGENTS.md. Corrigé, sauf déstructuration dans ArticleCard.test.tsx |
| US9 citée par le plan, photos dans US1 | low | rejet | Ne concerne que le plan, aucun défaut de code |

## Verification

- `dotnet build src/Collector.sln` et tests `Category=Unit`
- `npm run lint`, `npm test`, `npx tsc --noEmit` dans `src/frontend/web`
- Intégration et acceptation : en CI (Docker exclu sur ce poste)
