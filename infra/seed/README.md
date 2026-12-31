# Données de démonstration

Remplit un environnement : 9 catégories, 3 vendeurs, 1 acheteur, 5 boutiques et 33 articles avec photos.
Le script passe par les API publiques du site : les articles suivent le contrôle automatique normal, et
aucun service ne contient de code de démonstration. Seul prérequis : Python 3.10 ou plus.

```bash
python3 infra/seed/seed.py https://dev.collector.romainmurier.com
```

Il demande l'email et le mot de passe d'un compte **administrateur** existant (`Admin__Emails`), puis un
mot de passe à donner aux comptes de démonstration. Rien n'est affiché ni enregistré.

- **Comptes** : adresses dérivées de celle de l'admin (`nom+vendeur1@...`, `nom+acheteur@...`), leurs mails
  de confirmation arrivent donc dans sa boîte.
- **Paiements** : chaque vendeur reçoit une identité et un RIB de test Stripe, pour que ses articles soient
  achetables. Avec une clé Stripe réelle, le script s'arrête
  sans publier d'article.
- **Relance** : ce qui existe déjà est gardé, les articles retirés ou manquants sont recréés. Reprendre le
  même mot de passe de démonstration.
- **Catégories vides** : « Figurines » et « Baskets » n'ont pas d'article, pour en publier un en direct.
- **Durée** : quelques minutes, le site limitant les connexions à 10 par minute.

Contenu dans `catalogue.json`, photos libres de droits dans `photos/` (voir `CREDITS.md`).
Tests : `python3 -m unittest discover -s infra/seed`.
