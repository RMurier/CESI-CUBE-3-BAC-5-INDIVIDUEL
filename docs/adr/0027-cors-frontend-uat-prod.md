# 0027. CORS frontend uat et prod non traité dans les fichiers de développement

- Statut : Accepté
- Date : 2026-10-24

## Contexte

Les services qui reçoivent des appels du frontend lisent l'origine autorisée dans
`Cors:FrontendOrigin`. Seule l'origine locale (`http://localhost:3000`) est câblée dans les
`appsettings.Development.json`. Dans K8s, `Cors__FrontendOrigin` du ConfigMap pointe déjà vers le
domaine de chaque environnement (voir [0018](0018-nom-de-domaine.md)).

## Décision

L'écart est **non traité** : les fichiers `appsettings.Development.json` ne gardent que l'origine
locale.

## Conséquences

- Aucun impact sur les trois environnements K8s, qui ont la bonne valeur par le ConfigMap.
- L'écart ne concerne que les fichiers de développement local.
- Limite connue, jugée non bloquante pour la soutenance.
