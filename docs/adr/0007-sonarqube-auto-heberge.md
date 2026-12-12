# 0007. SonarQube auto-hébergé pour la qualité de code

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Les consignes demandent de mesurer la qualité logicielle (dette technique, couverture). Un serveur
SonarQube est déjà en place côté utilisateur.

## Décision

L'analyse de code passe par le **SonarQube auto-hébergé existant**, appelé par le job `sonar` du
pipeline avec les secrets de dépôt `SONAR_HOST_URL` et `SONAR_TOKEN`.

## Conséquences

- Aucun nouvel outil à opérer.
- Une seule analyse couvre le backend .NET (couverture opencover) et le frontend (couverture Jest
  lcov), au lieu de deux projets séparés (journal §13, 2026-10-16).
- Le scanner doit encadrer la compilation et les tests (`begin` / `end`) : le job `sonar` refait
  donc son propre cycle de build et de tests, et ne démarre qu'une fois les jobs de tests verts.
- La CI bloque sur le Quality Gate.
- SonarQube fournit deux des indicateurs qualité de la section 9 (couverture, dette technique).
