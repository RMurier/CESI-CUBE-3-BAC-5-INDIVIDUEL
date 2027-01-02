---
title: 'Formulaire d''article : erreurs signalées sur le moment'
type: 'feature'
ticket: ''
created: '2027-01-02'
status: 'built'
baseline_revision: '4569d0ec6a55abb297081c2569e4ac9571cbc321'
route: 'oneshot'
route_source: 'pinned'
risk: 'medium'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Un champ rempli d'espaces part au contrôle, un texte collé trop long est coupé sans prévenir, et le serveur
ne vérifie ni le texte ni le prix à la création.

**Approach:** Signaler chaque erreur sous son champ, sur le moment, et empêcher l'envoi tant qu'il en reste une : champs
obligatoires et tailles maximales. Le serveur applique les mêmes règles à la création et à la modification.

</frozen-after-approval>

## Acceptance Criteria

- Quand un champ obligatoire est quitté ou vidé sans contenu (espaces compris), l'erreur s'affiche sous le champ.
- Quand un texte dépasse sa taille maximale, l'erreur et le compteur s'affichent pendant la frappe, sans couper le texte.
- Quand le vendeur envoie un formulaire invalide, rien ne part, toutes les erreurs s'affichent et la première est sélectionnée.
- Quand une photo a un mauvais format, pèse plus de 20 Mo, ou qu'il y en a plus de cinq, l'erreur s'affiche dès le choix.
- Quand l'API reçoit une création invalide, elle répond 400 avec un message et n'enregistre rien.
- Le titre et la description affichent « saisi / maximum caractères », les photos « choisies / maximum » (demande utilisateur).

## Review Triage Log

Revue rapide du 2027-01-02, 6 constats, tous corrigés : erreur de chargement effacée à l'envoi, focus invisible sur un champ en
erreur, prix illisible annoncé comme absent, message de l'API non testé, erreur de photo non testée avant l'envoi, backlog périmé.

## Verification

- Jest, ESLint et types côté site ; tests unitaires Catalog en local ; intégration et acceptation en CI.
