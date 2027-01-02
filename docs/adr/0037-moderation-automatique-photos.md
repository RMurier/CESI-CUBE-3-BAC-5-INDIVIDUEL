# 0037. Contrôle automatique des articles, photos comprises

- Statut : Accepté
- Date : 2027-01-02

## Contexte

Le sujet demande un contrôle avant chaque mise en ligne, « automatisé le plus possible pour éviter l'intervention humaine ».
Jusqu'ici, seuls le texte et le prix étaient contrôlés. Personne ne regardait les photos avant publication.

## Décision

Le service Moderation rend un verdict parmi trois :

| Verdict | Quand | Suite |
|---|---|---|
| Accepté | Aucune règle déclenchée | En ligne, sans intervention |
| Refusé | Titre manquant, description trop courte, prix nul, email, téléphone ou adresse web dans le texte, photo choquante (score de 0,9 ou plus) | Motif affiché au vendeur, qui peut corriger |
| À vérifier | Prix de plus de 50 000 €, dix chiffres collés (téléphone ou référence), mot évoquant une copie ou un objet interdit, image animée, photo incertaine (de 0,4 à 0,9), photo impossible à analyser | Décision d'un administrateur, onglet « Modération » |

- Les photos sont analysées par un **modèle libre** (`Falconsai/nsfw_image_detection`, Apache 2.0, version compressée de 87 Mo)
  qui tourne dans le service Moderation. Sa version et son empreinte sont figées dans le `Dockerfile`.
- Moderation demande les photos à Catalog par une route interne protégée par clé. Elles ne sont pas encore publiques.
- **En cas de panne, l'article n'est jamais mis en ligne par défaut** : il attend un administrateur.
- `IPhotoAnalyzer` permet de brancher un autre modèle ou un service externe, comme `IFraudDetector` pour la fraude.

Écarté : un service d'analyse en ligne. Plus complet, mais payant, avec une clé à gérer et des photos envoyées à un tiers.

## Conséquences

- Mesures du 2027-01-02 : environ 0,3 s par photo et 250 Mo de mémoire sur un poste de développement. Aucune fausse alerte sur les
  38 photos de démonstration.
- La détection d'une image réellement choquante n'a pas été mesurée par nous : nous nous appuyons sur les résultats publiés avec
  le modèle. Les seuils sont à ajuster avec de vrais cas.
- Le modèle ne reconnaît ni une contrefaçon, ni une photo sans rapport avec l'article. L'administrateur voit les derniers articles
  créés avec leur photo et peut les retirer.
- Titre, description et prix sont déjà vérifiés par le formulaire, puis par Catalog : ces règles de Moderation (dont le prix de plus
  de 50 000 €) ne sont plus qu'une seconde sécurité.
- Le vendeur peut corriger un article « à vérifier » : il repasse alors par le contrôle automatique.
- En local, sans `PhotoAnalysis__ModelPath` ni `Maintenance__ApiKey`, chaque article attend un administrateur.
- Pendant une mise à jour, un article soumis entre l'arrivée des deux services peut être refusé, ou passer sans contrôle des photos.
- Un changement de prix seul s'applique sans nouveau contrôle ; il reste signalé à la détection de fraude.
