# 0026. Édition Developer de SQL Server conservée en prod

- Statut : Accepté
- Date : 2026-10-24

## Contexte

Les instances SQL Server utilisent l'édition Developer, dont la licence ne couvre pas une vraie
mise en production commerciale. La revue des livrables du 2026-10-24 a posé la question pour
l'environnement prod.

## Décision

**L'édition Developer est conservée partout**, prod comprise : pas de bascule vers une licence
Standard ou Enterprise, ni vers une offre managée.

## Conséquences

- Aucun coût de licence, aucun changement d'image ni de chart.
- Le risque de licence est accepté explicitement : Collector.shop est un POC d'évaluation
  académique, pas une mise en production commerciale.
- Une vraie mise en production demanderait de revoir ce point : licence ou base managée.
