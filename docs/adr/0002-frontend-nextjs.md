# 0002. Frontend Next.js (React), SPA complet

- Statut : Accepté
- Date : 2026-10-11

## Contexte

La soutenance doit montrer un parcours utilisateur réel de bout en bout (visiteur, acheteur,
vendeur, administrateur). Le choix de Next.js a été demandé explicitement par l'utilisateur.

## Décision

Le frontend est une application **Next.js (React, App Router, TypeScript, Tailwind)** dans
`src/frontend/web/`, construite en `output: "standalone"` pour l'image Docker. Elle appelle
directement les API des services exposées par Traefik.

## Conséquences

- Le parcours complet est démontrable en soutenance : catalogue, inscription, boutique, publication
  d'article avec suivi de la modération, achat Stripe, notifications, back-office `/admin`
  (sections 5 et 10.1 du README).
- Le frontend porte ses propres protections : headers de sécurité (HSTS, CSP en production),
  renouvellement automatique du jeton d'accès.
- Le frontend entre dans la chaîne qualité : lint, tests Jest, couverture envoyée à Sonar,
  `npm audit` bloquant en CI.
- Next.js 16 évolue vite : son guide embarqué (`node_modules/next/dist/docs/`) fait référence
  plutôt que les habitudes des versions précédentes.
