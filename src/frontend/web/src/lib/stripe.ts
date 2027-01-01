import type { Stripe, TokenResult } from "@stripe/stripe-js";
import { loadStripe } from "@stripe/stripe-js/pure";

/**
 * Stripe.js tourne dans notre page : l'identité, l'IBAN et la carte partent du navigateur vers Stripe
 * et reviennent sous forme de jetons, seuls transmis à Collector. Le script vient obligatoirement de
 * js.stripe.com (exigence PCI) et n'est chargé que sur les écrans de paiement.
 */
const instances: Map<string, Promise<Stripe | null>> = new Map();

export async function getStripe(publishableKey: string): Promise<Stripe> {
  const locale: "fr" | "en" = document.documentElement.lang === "en" ? "en" : "fr";
  const key: string = `${publishableKey} ${locale}`;
  let instance: Promise<Stripe | null> | undefined = instances.get(key);
  if (!instance) {
    instance = loadStripe(publishableKey, { locale });
    instances.set(key, instance);
    // Un échec de chargement (réseau) ne doit pas rester en mémoire : on pourra réessayer.
    instance.catch(() => instances.delete(key));
  }
  const stripe: Stripe | null = await instance;
  if (!stripe) throw new Error("Le service de paiement est indisponible.");
  return stripe;
}

export interface SellerIdentity {
  firstName: string;
  lastName: string;
  /** Format AAAA-MM-JJ (champ date). */
  birthDate: string;
  phone: string;
  addressLine: string;
  postalCode: string;
  city: string;
}

function tokenIdOrThrow(result: TokenResult): string {
  if (result.error) throw new Error(result.error.message ?? "Ces informations n'ont pas été acceptées.");
  return result.token.id;
}

/** "06 12 34 56 78" devient "+33612345678" ; un numéro déjà international est gardé. */
export function toInternationalPhone(phone: string): string {
  const compact: string = phone.replace(/[^\d+]/g, "");
  return compact.startsWith("0") && !compact.startsWith("00") ? `+33${compact.slice(1)}` : compact.replace(/^00/, "+");
}

export async function createIdentityToken(publishableKey: string, identity: SellerIdentity): Promise<string> {
  const stripe: Stripe = await getStripe(publishableKey);
  const [year, month, day]: number[] = identity.birthDate.split("-").map(Number);
  return tokenIdOrThrow(
    await stripe.createToken("account", {
      business_type: "individual",
      individual: {
        first_name: identity.firstName.trim(),
        last_name: identity.lastName.trim(),
        dob: { day, month, year },
        phone: toInternationalPhone(identity.phone),
        address: {
          line1: identity.addressLine.trim(),
          postal_code: identity.postalCode.trim(),
          city: identity.city.trim(),
          country: "FR",
        },
      },
      tos_shown_and_accepted: true,
    }),
  );
}

export async function createBankAccountToken(publishableKey: string, holderName: string, iban: string): Promise<string> {
  const stripe: Stripe = await getStripe(publishableKey);
  const accountNumber: string = iban.replace(/\s/g, "").toUpperCase();
  return tokenIdOrThrow(
    await stripe.createToken("bank_account", {
      country: accountNumber.slice(0, 2),
      currency: "eur",
      account_number: accountNumber,
      account_holder_name: holderName.trim(),
      account_holder_type: "individual",
    }),
  );
}

async function uploadDocument(publishableKey: string, document: File): Promise<string> {
  const body: FormData = new FormData();
  body.append("purpose", "identity_document");
  body.append("file", document);
  const response: Response = await fetch("https://uploads.stripe.com/v1/files", {
    method: "POST",
    headers: { Authorization: `Bearer ${publishableKey}` },
    body,
  });
  if (!response.ok) throw new Error("Ce document n'a pas pu être envoyé (JPG, PNG ou PDF, 10 Mo maximum).");
  const file: { id: string } = await response.json();
  return file.id;
}

export type DocumentKind = "identity" | "address";

/** Envoie un justificatif directement à Stripe, puis le rattache au vendeur par un jeton. */
export async function createDocumentToken(publishableKey: string, kind: DocumentKind, front: File, back?: File): Promise<string> {
  const [frontId, backId]: (string | undefined)[] = await Promise.all([
    uploadDocument(publishableKey, front),
    back ? uploadDocument(publishableKey, back) : undefined,
  ]);
  const files: { front?: string; back?: string } = backId ? { front: frontId, back: backId } : { front: frontId };
  const stripe: Stripe = await getStripe(publishableKey);
  return tokenIdOrThrow(
    await stripe.createToken("account", {
      business_type: "individual",
      individual: { verification: kind === "identity" ? { document: files } : { additional_document: files } },
    }),
  );
}
