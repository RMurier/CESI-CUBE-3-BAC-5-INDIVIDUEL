# Frontend Collector.shop

Next.js (App Router, TypeScript, Tailwind). Parcours visiteur, acheteur, vendeur et admin.
Architecture et décisions : [README du projet](../../../README.md).

## Lancer en local

Les API doivent tourner (`dotnet run` dans chaque `src/services/*/*.Api`).

```bash
cp .env.local.example .env.local   # URL des API locales
npm ci
npm run dev                        # http://localhost:3000
```

## Vérifier

```bash
npm run lint
npm test       # Jest, dont l'accessibilité (axe-core)
npm run build
```

## Pages

| Route | Rôle |
|---|---|
| `/`, `/articles/[id]` | Catalogue public, détail et achat |
| `/login`, `/register` | Connexion et inscription |
| `/compte` | Devenir vendeur, boutiques |
| `/portefeuille` | Solde du vendeur, virement vers son RIB, saisie du RIB |
| `/boutiques/[shopId]` | Boutique et soumission d'un article |
| `/commandes`, `/commandes/[id]` | Commandes de l'acheteur |
| `/notifications` | Centres d'intérêt et notifications |
| `/admin` | Back-office (rôle Admin) |

## Structure

- `src/app/` : pages, avec leurs tests dans `__tests__/`
- `src/components/` : composants partagés
- `src/lib/` : session (`auth-context.tsx`), clients des API

En dev, uat et prod, les URL des API sont des chemins relatifs figés au build de l'image et routés par Traefik.
