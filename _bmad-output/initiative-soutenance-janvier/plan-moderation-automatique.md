---
title: 'Modération automatique des articles, photos comprises'
type: 'feature'
ticket: ''
created: '2027-01-02'
status: 'built'
baseline_revision: '86759d7'
route: 'oneshot'
route_source: 'pinned'
risk: 'high'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Le sujet demande un contrôle avant mise en ligne « automatisé le plus possible pour éviter l'intervention humaine ».
Aujourd'hui, les photos ne sont pas regardées et l'administrateur ne voit ni photo ni motif.

**Approach:** Automatiser au maximum : chaque article est accepté ou refusé seul, photos comprises. Seuls les cas douteux
attendent un administrateur. Les articles créés apparaissent dans la partie modération du back-office, avec photo et verdict.

</frozen-after-approval>

## Acceptance Criteria

- Quand un article ne déclenche aucune règle, il est mis en ligne sans intervention.
- Quand le texte contient un email, un téléphone ou un lien, l'article est refusé avec son motif.
- Quand une photo est très probablement choquante, l'article est refusé ; si le score est incertain, il attend un administrateur.
- Quand le prix dépasse 50 000 €, quand le texte évoque une copie ou un objet interdit, ou quand une photo ne peut pas être analysée, l'article attend
  un administrateur. Il n'est jamais mis en ligne par défaut.
- L'administrateur voit les articles à vérifier et les derniers contrôlés, et peut accepter, refuser ou retirer.
- Les photos d'un article non publié ne sont servies qu'à un administrateur et au service Moderation.

## Implementation Notes

- Le modèle d'images tourne dans le service Moderation : aucune photo n'est envoyée à un tiers (ADR 0037).
- L'événement de soumission porte les identifiants des photos : Moderation ne peut pas juger les anciennes par erreur.

## Review Triage Log

Revue rapide du 2027-01-02, 14 constats.

- Corrigés : notification perdue si le verdict devance l'enregistrement ; ISBN et dates pris pour un téléphone ; formats de téléphone
  et adresses web manqués ; mots de copie manqués ; vendeur bloqué pendant la vérification ; expression trop longue à analyser ;
  images animées ; titre de la liste ; erreur effacée par le chargement des photos ; mémoire demandée.
- Documentés (ADR 0037) : comportement pendant une mise à jour et en local.
- Acceptés : au-delà de 50 000 €, le formulaire refuse déjà ; la règle protège les appels directs à l'API.
- Reporté (`deferred-work.md`) : article dont le contrôle n'a jamais répondu.

## Verification

- Tests unitaires Moderation (34) et Catalog (68) réussis, analyseur Sonar local sans défaut bloquant ni critique.
- Analyse réelle en C# sur 17 images : mêmes scores que la référence, image illisible ou trop grande refusée par l'analyse.
- Intégration et acceptation : en CI.
