/** Textes composés hors des composants, surtout par les services : motif français, puis anglais où {0}, {1}… reprennent les parties variables. */
export const SERVER_TEXTS: readonly (readonly [RegExp, string])[] = [
  // Notifications
  [/^Nouvel article correspondant à votre intérêt « (.*?) » : (.*) \((.*)\)$/, "New item matching your interest “{0}”: {1} ({2})"],
  [/^Le prix de « (.*) » a baissé : (.*) → (.*)$/, "The price of “{0}” dropped: {1} → {2}"],
  [/^Le prix de « (.*) » a augmenté : (.*) → (.*)$/, "The price of “{0}” went up: {1} → {2}"],
  [/^Un acheteur propose (.*?) pour « (.*) »\.$/, "A buyer offers {0} for “{1}”."],
  [/^Le vendeur propose (.*?) pour « (.*) »\.$/, "The seller offers {0} for “{1}”."],
  [/^Votre offre de (.*?) pour « (.*) » est acceptée\.$/, "Your offer of {0} for “{1}” has been accepted."],
  [/^L'acheteur accepte (.*?) pour « (.*) »\.$/, "The buyer accepts {0} for “{1}”."],
  [/^Le vendeur refuse (.*?) pour « (.*) »\.$/, "The seller declined {0} for “{1}”."],
  [/^L'acheteur refuse (.*?) pour « (.*) »\.$/, "The buyer declined {0} for “{1}”."],
  [/^Votre colis « (.*) » est parti\. Confirmez la réception dès que vous l'avez\.$/, "Your parcel “{0}” is on its way. Confirm delivery as soon as you have it."],
  [/^Paiement confirmé : (.*) \((.*)\)\. Le vendeur va préparer l'envoi\.$/, "Payment confirmed: {0} ({1}). The seller will prepare the parcel."],
  [
    /^Votre article « (.*) » est vendu\. Envoyez le colis puis confirmez l'envoi : vous recevrez (.*)\.$/,
    "Your item “{0}” is sold. Send the parcel, then confirm it: you will receive {1}.",
  ],
  [/^« (.*) » a été reçu : (.*) arrivent dans votre portefeuille\.$/, "“{0}” has been delivered: {1} is on its way to your wallet."],
  [/^Le colis est parti\. Numéro de suivi : (.*)\.$/, "The parcel has been sent. Tracking number: {0}."],
  // Messages automatiques de la conversation
  [/^Nouvelle offre : (.*)\.$/, "New offer: {0}."],
  [/^Offre de (.*) acceptée\.$/, "Offer of {0} accepted."],
  [/^Offre de (.*) refusée\.$/, "Offer of {0} declined."],
  // Contrôle automatique et erreurs
  [/^Donnez un titre de (.*) caractères au maximum\.$/, "Enter a title of {0} characters at most."],
  [/^Écrivez une description de (.*) à (.*) caractères\.$/, "Write a description of {0} to {1} characters."],
  [/^(\d+) photos au maximum\.$/, "{0} photos at most."],
  [/^Une photo ne doit pas dépasser (\d+) Mo\.$/, "A photo must not exceed {0} MB."],
  [/^Description trop courte \(minimum (.*) caractères\)\.$/, "Description too short (minimum {0} characters)."],
  [/^Prix suspect : supérieur au seuil de (.*), nécessite une revue manuelle\.$/, "Suspicious price: above the limit of {0}, needs a manual review."],
  [/^« (.*) » n'est pas une image lisible\.$/, "“{0}” is not a readable image."],
  [/^Votre message dépasse (.*) caractères\.$/, "Your message is longer than {0} characters."],
  [/^Vous ne pouvez pas encore supprimer votre compte : .*$/, "You cannot delete your account yet: finish your orders and empty your wallet first."],
  [/^Votre compte est suspendu\. Pour toute réclamation, merci de contacter (.*)\.$/, "Your account is suspended. To appeal, please contact {0}."],
  // Données de démonstration
  [/^Données créées, mais (.*) vendeur\(s\) ne peuvent pas encore vendre\. La raison est indiquée ci-dessus\.$/, "Data created, but {0} seller(s) cannot sell yet. The reason is shown above."],
  [/^Arrêt : (.*)$/, "Stopped: {0}"],
];

/** Début des messages écrits par le site dans une conversation : les autres sont de la main des gens. */
export const AUTOMATIC_MESSAGE: RegExp =
  /^(Commande payée\. Le colis doit|Le colis est parti\.|Colis reçu\. Le vendeur est payé|Nouvelle offre : |Offre de .* (acceptée|refusée)\.$|\[message )/;

/** Noms donnés par le site quand la personne n'en a pas ou plus. */
export const PLACEHOLDER_NAMES: readonly string[] = ["Compte supprimé", "Acheteur", "Vendeur"];
