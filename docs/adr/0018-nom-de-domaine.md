# 0018. Nom de domaine romainmurier.com

- Statut : Accepté
- Date : 2026-10-14

## Contexte

HTTPS de bout en bout (section 8) demande un vrai nom de domaine pour obtenir des certificats Let's
Encrypt. Les fichiers de valeurs Helm contenaient des domaines factices (`CHANGE_ME.example.com`).

## Décision

Le domaine personnel de l'utilisateur, **romainmurier.com**, porte les trois environnements :
`dev.collector.romainmurier.com` (dev), `uat.collector.romainmurier.com` (uat) et
`collector.romainmurier.com` (prod).

## Conséquences

- Domaine déjà configurable : DNS chez le registrar, certificats par cert-manager et Let's Encrypt
  (HTTP-01), valides sur les trois domaines depuis le 2026-10-24.
- Chaque fichier `values-<env>.yaml` porte son domaine ; `Cors__FrontendOrigin` du ConfigMap en
  dérive (voir [0027](0027-cors-frontend-uat-prod.md)).
- Les outils de monitoring ont aussi leur sous-domaine (`grafana.collector.romainmurier.com`,
  `headlamp.collector.romainmurier.com`).
- Les ports 80 et 443 du serveur doivent rester joignables pour le renouvellement des certificats.
