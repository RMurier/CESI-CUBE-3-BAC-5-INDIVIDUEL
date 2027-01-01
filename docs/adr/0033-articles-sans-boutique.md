# 0033. Des articles, sans boutique à l'écran

- Statut : Accepté
- Date : 2026-12-31

## Contexte

Le vendeur devait créer une boutique avant de publier son premier article. L'utilisateur veut un parcours plus simple :
« juste des articles ». Le sujet dit qu'un vendeur « peut » créer plusieurs boutiques et qu'il doit être clairement
identifié comme vendeur particulier.

## Décision

- Le site ne montre plus de boutique : on publie depuis `/vendre`, on suit ses articles dans `/mes-articles`.
- `POST /articles` range l'article dans une entité `Shop` au nom du vendeur, créée au premier article.
- La page d'un article affiche « Vendu par X, vendeur particulier ».
- `Shop` et ses routes restent en place pour les données existantes, les données de démonstration et les tests.

## Conséquences

- Une étape de moins avant de vendre.
- Aucune migration, et les boutiques peuvent revenir à l'écran sans toucher à la base.
- Le modèle garde une notion que l'utilisateur ne voit pas.
- La possibilité de plusieurs boutiques, citée par le sujet, n'est plus démontrable à l'écran.
