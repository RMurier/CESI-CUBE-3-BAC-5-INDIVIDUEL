---
type: epic
title: "Les connexions réussies et échouées sont tracées dans Omnia"
parent: initiative-soutenance-janvier
covers: [CAP-2]
okrs: []
invariants: [INV-3]
sources:
  - _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md
companions: []
after: []
refined: true
risk: low
---

# Les connexions réussies et échouées sont tracées dans Omnia

## Description

Les connexions réussies partent déjà vers Omnia (TrackLoginAsync). Les échecs (mauvais mot de passe, compte suspendu, limite de débit atteinte) n'y apparaissent pas, alors qu'ils signalent une attaque par force brute.

## Outcome

L'exploitant voit dans Omnia les connexions et les tentatives échouées, sans donnée personnelle en clair.

## Invariants

- **INV-3 — Données personnelles:** hérité de l'initiative.

## Requirements

- **E02-REQ-01 — Mauvais identifiants:** WHEN une connexion échoue sur un email inconnu ou un mot de passe faux, Identity shall envoyer à Omnia un log de niveau warning.
- **E02-REQ-02 — Compte suspendu:** WHEN un compte suspendu tente de se connecter, Identity shall envoyer à Omnia un log de niveau warning distinct.
- **E02-REQ-03 — Limite de débit:** WHEN la limite de débit des routes d'authentification rejette une requête, Identity shall envoyer à Omnia un log de niveau warning.
- **E02-REQ-04 — Cause lisible:** Chaque log d'échec de connexion shall porter sa cause parmi « identifiants invalides », « compte suspendu », « limite atteinte ».
- **E02-REQ-05 — Pas de donnée personnelle:** IF un log d'échec de connexion part vers Omnia, THEN il shall exclure l'email et le mot de passe en clair.
- **E02-REQ-06 — Corrélation:** Chaque log d'échec de connexion shall porter un identifiant d'email haché, identique pour un même email.

## Story Coverage Matrix

| Story | Chunky Vertical Slice | Requirements Covered | Binding Invariants | OKRs Moved |
| --- | --- | --- | --- | --- |
| **S1** | Les échecs de connexion apparaissent dans Omnia avec leur cause, sans donnée personnelle | E02-REQ-01 à E02-REQ-06 | INV-3 | — |

## Done when

- Un échec de connexion produit un log Omnia avec sa cause, sans email ni mot de passe en clair.
- Le plafond de 60 logs/min d'AddOmniaLogging protège Omnia d'une attaque par force brute.

## References

- parent — _bmad-output/initiative-soutenance-janvier/initiative-soutenance-janvier.md, section Capabilities

## Notes

- Decision: 2026-12-05 — l'email est remplacé par un hachage SHA-256 tronqué : assez pour repérer une attaque sur un même compte, sans exposer l'adresse (INV-3).
