---
title: 'Choix des notifications et résumé quotidien'
type: 'feature'
ticket: ''
created: '2027-01-01'
status: 'built'
baseline_revision: 'a8a0f9e'
route: 'oneshot'
route_source: 'pinned'
risk: 'medium'
review: 'quick'
review_source: 'pinned'
lenses_ran: ['quick']
review_loop_iteration: 0
context: ['{project-root}/AGENTS.md', '{project-root}/src/frontend/web/AGENTS.md']
---

<frozen-after-approval reason="human-owned intent, do not modify unless human renegotiates">

## Intent

**Problem:** Une offre de prix ne prévient personne hors des messages. On ne choisit ni le canal ni la fréquence des notifications.

**Approach:** Notification et email à chaque offre. Par sujet (centres d'intérêt, offres) : sur le site ou non, et email tout de suite,
un résumé par jour ou jamais. Le résumé est déclenché par Airflow.

</frozen-after-approval>

## Implementation Notes

- `Notifier` applique les choix ; `DigestSender` envoie par lots de 5 personnes, réservées avant l'envoi.
- Commandes, confirmation du compte et mot de passe partent toujours.
- Une personne dont deux mots-clés correspondent n'est prévenue qu'une fois.
- Données de démonstration : l'acheteur a deux centres d'intérêt et le résumé quotidien.

## Review Triage Log

- Corrigé (moyen) : endpoint interne sans filtrage par adresse IP ; résumé en échec jamais réessayé ni signalé.
- Corrigé (faible) : clé absente prise pour une ancienne version, export RGPD incomplet, choix d'un compte enregistrés sur un autre,
  double enregistrement simultané, centres d'intérêt de démonstration incomplets.

## Verification

- Compilation, tests unitaires, `tsc`, ESLint, Jest et `next build` verts en local. Tests d'intégration en CI.
