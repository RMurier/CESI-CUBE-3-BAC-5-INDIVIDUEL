---
title: "Popup d'offre, recommandations, modification d'article et test de charge"
type: 'feature'
ticket: ''
created: '2027-01-01'
status: 'built'
baseline_revision: '9e26fb3'
route: 'oneshot'
route_source: 'pinned'
risk: 'high'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md', '{project-root}/src/frontend/web/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Le formulaire d'offre prend de la place et n'existe que dans les messages. Le catalogue ne recommande rien, alors que le
sujet le demande. Un vendeur ne peut ni modifier ni retirer son article. La montée en charge n'a pas de script simple.

**Approach:** Un bouton « Faire une offre » ouvre une fenêtre, sur l'article et dans la conversation. Rangée « Pour vous » selon les
centres d'intérêt. « Modifier » et « Retirer » dans « Mes articles ». Script `load-tests/demo.sh` pour la vidéo. Dev seulement.

</frozen-after-approval>

## Implementation Notes

- Contenu modifié : paiement en attente annulé, article remis en contrôle, sans nouvelle annonce aux abonnés une fois remis en ligne.
- Retrait refusé si l'article est payé ou si un paiement est en train de s'ouvrir.
- Le panneau d'achat et d'offre passe à la fin du fil, près du champ de message.

## Review Triage Log

- Corrigé (haut) : un achat lancé juste avant un retrait ou une modification pouvait encore être payé.
- Corrigé (moyen) : article retiré par un admin remis en ligne par une modification simultanée ; texte en contrôle ou refusé lisible par
  tous ; article bloqué en contrôle si RabbitMQ tombe.
- Corrigé (faible) : fermeture de la fenêtre pendant l'envoi, article retiré qui réapparaît, erreur d'achat non annoncée.
- Accepté (faible) : prix et texte changés ensemble, l'alerte de prix part pendant le contrôle. L'anti-fraude a besoin de l'évènement.

## Verification

- Compilation, tests unitaires, `tsc`, ESLint, Jest et `next build` verts en local. Tests d'intégration et d'acceptation en CI.
- `load-tests/demo.sh essai` lancé sur dev avec un visiteur : p95 à 70 ms, aucune erreur. La charge complète n'a pas été lancée.
