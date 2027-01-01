# 0036. Site en français et en anglais, sans dépendance

- Statut : Accepté
- Date : 2027-01-01

## Contexte

Le contexte de Collector prévoit une ouverture à l'international. Le site était en français uniquement depuis le 2026-12-05.

## Décision

- Le **texte français reste dans le code et sert de clé** : `t("Mes commandes")`. Les traductions sont dans un seul fichier,
  `src/frontend/web/src/lib/i18n/en.ts`.
- Langue choisie : le bouton de la barre du haut (cookie `lang`, un an), sinon la langue du navigateur, sinon le français.
- Le serveur lit ce choix et rend la page directement dans la bonne langue, attribut `lang` compris. Prix et dates suivent.
- Les services continuent de répondre en français ; le site traduit leurs messages, y compris ceux qui contiennent un titre ou un
  montant (`server-texts.ts`).
- Un test lit tout le code du site et échoue s'il manque une traduction.

Écarté : une bibliothèque comme `next-intl` (une dépendance de plus pour deux langues) et des adresses en `/en`, utiles surtout
au référencement.

## Conséquences

- Les emails, et ce que les vendeurs écrivent, restent en français. Les catégories de base sont traduites, pas celles ajoutées ensuite.
- Un message de service modifié sans sa traduction s'affiche en français, jamais vide. Le test ne couvre pas ces messages.
- L'avancement de la création des données de démonstration (administrateur seulement) reste en français.
- Toutes les pages sont rendues à la demande, car elles dépendent du cookie.
- Une troisième langue demande un fichier de plus et de remplacer le bouton par une liste.
