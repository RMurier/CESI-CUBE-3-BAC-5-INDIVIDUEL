---
id: 1
type: story
title: "Les échecs de connexion apparaissent dans Omnia"
parent: epic-tracage-connexions
covers: [E02-REQ-01, E02-REQ-02, E02-REQ-03, E02-REQ-04, E02-REQ-05, E02-REQ-06]
okrs: []
invariants: [INV-3]
context:
  - README.md
after: []
refined: true
hitl: false
risk: low
---

# Les échecs de connexion apparaissent dans Omnia

## Description

Rendre visibles dans Omnia les tentatives de connexion refusées, pour repérer une attaque par force brute, sans y faire transiter de donnée personnelle.

## Requirements

- **E02-REQ-01 — Mauvais identifiants:** WHEN une connexion échoue sur un email inconnu ou un mot de passe faux, Identity shall envoyer à Omnia un log de niveau warning.
- **E02-REQ-02 — Compte suspendu:** WHEN un compte suspendu tente de se connecter, Identity shall envoyer à Omnia un log de niveau warning distinct.
- **E02-REQ-03 — Limite de débit:** WHEN la limite de débit des routes d'authentification rejette une requête, Identity shall envoyer à Omnia un log de niveau warning.
- **E02-REQ-04 — Cause lisible:** Chaque log d'échec de connexion shall porter sa cause parmi « identifiants invalides », « compte suspendu », « limite atteinte ».
- **E02-REQ-05 — Pas de donnée personnelle:** IF un log d'échec de connexion part vers Omnia, THEN il shall exclure l'email et le mot de passe en clair.
- **E02-REQ-06 — Corrélation:** Chaque log d'échec de connexion shall porter un identifiant d'email haché, identique pour un même email.

## Invariants & Boundaries

- Binding invariants: `INV-3` (données personnelles)
- Must not change: les codes HTTP renvoyés par `/auth/login` (401, 403, 429), le suivi des connexions réussies déjà en place.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-01, 04, 06 | Login avec mot de passe faux | Log warning « identifiants invalides » avec email haché | Test d'intégration (faux IOmniaClient) |
| E02-REQ-02 | Login d'un compte suspendu | Log warning « compte suspendu » | Test d'intégration |
| E02-REQ-03 | Dépassement de la limite de débit | Log warning « limite atteinte » | Test d'intégration |
| E02-REQ-05 | Tous les cas ci-dessus | Ni l'email ni le mot de passe dans le log | Assertion sur le contenu envoyé |
| E02-REQ-06 | Deux échecs sur le même email | Même identifiant haché | Test unitaire |

Verify: sur l'environnement dev, trois connexions refusées (mauvais mot de passe, compte suspendu, rafale) apparaissent dans Omnia avec leur cause et sans email en clair.

## References

- parent — _bmad-output/initiative-soutenance-janvier/tickets/epic-tracage-connexions/epic-tracage-connexions.md, section Requirements
- readme — README.md, section 8 Sécurité (DevSecOps)
