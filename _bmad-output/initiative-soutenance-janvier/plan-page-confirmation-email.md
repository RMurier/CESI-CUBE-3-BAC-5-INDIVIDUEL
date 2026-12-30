---
title: 'Page de confirmation d''email soignée'
type: bugfix
ticket: ''
created: '2026-12-30'
status: built
baseline_revision: '2733018c9b6d9a04900382c8e9666e02dcc141da'
route: oneshot
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La page ouverte depuis l'email de confirmation affiche des accents cassés (« confirmÃ© ») et n'a ni mise en page ni retour vers le site.

**Approach:** Identity continue de servir la page (ADR 0029), en UTF-8 déclaré, au style du site (clair et sombre), avec un bouton vers la page d'accueil. Même traitement pour le lien invalide ou expiré, qui garde son code 400. Signal de réussite : la page s'affiche avec ses accents et le bouton ramène à l'accueil de l'environnement.

</frozen-after-approval>

## Implementation Notes

- Route oneshot : une page et ses tests, moins de 100 lignes de code, aucun changement de contrat.

- Les tirets longs, demandés dans le même message, sont une retouche de ponctuation indépendante : commit séparé.
- Rendu vérifié par capture (thème sombre), pages de réussite et d'erreur.

## Plan Change Log

## Review Triage Log

- `low`, patch : le message d'erreur renvoyait au « dernier email », or un seul est envoyé. Texte remplacé (compte utilisable, ADR 0029).
- `low`, patch : un lien sans jeton donnait le 400 nu du framework. Jeton facultatif, même page d'erreur, tests ajoutés.
- `false` : tirets longs absents du plan. Traités dans un commit séparé, noté plus haut.
- `low`, patch : commentaire du middleware Traefik (« jamais de HTML ») corrigé.

## Verification

**Commands:**
- `dotnet build src/services/Identity/Identity.Api.Tests` -- expected: 0 avertissement
- `dotnet test src/services/Identity/Identity.Api.Tests --filter "Category=Unit"` -- expected: réussite
