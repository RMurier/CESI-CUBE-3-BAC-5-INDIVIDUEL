"use client";

import { useEffect, useState, type FormEvent } from "react";
import { getPayoutStatus, savePayoutAccount, type PayoutStatus, type PayoutTokens } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";
import { createBankAccountToken, createDocumentToken, createIdentityToken, type DocumentKind, type SellerIdentity } from "@/lib/stripe";

const FIELD_CLASS = "rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]";
const BUTTON_CLASS = "w-fit rounded-full bg-foreground px-5 py-2 text-background disabled:opacity-50";
const SAVE_ERROR = "Impossible d'enregistrer vos informations de paiement.";

interface FieldProps {
  label: string;
  name: string;
  type?: string;
  autoComplete?: string;
  placeholder?: string;
}

function Field({ label, name, type = "text", autoComplete, placeholder }: Readonly<FieldProps>) {
  return (
    <label className="flex flex-col gap-1 text-sm">
      {label}{" "}
      <input required name={name} type={type} autoComplete={autoComplete} placeholder={placeholder} className={FIELD_CLASS} />
    </label>
  );
}

function text(data: FormData, name: string): string {
  const value: FormDataEntryValue | null = data.get(name);
  return typeof value === "string" ? value : "";
}

/** Crée les jetons à partir du formulaire : les valeurs saisies ne partent que vers Stripe. */
type BuildTokens = (data: FormData, publishableKey: string) => Promise<PayoutTokens>;

async function fullSetupTokens(data: FormData, publishableKey: string): Promise<PayoutTokens> {
  const identity: SellerIdentity = {
    firstName: text(data, "firstName"),
    lastName: text(data, "lastName"),
    birthDate: text(data, "birthDate"),
    phone: text(data, "phone"),
    addressLine: text(data, "addressLine"),
    postalCode: text(data, "postalCode"),
    city: text(data, "city"),
  };
  const [accountToken, bankAccountToken]: string[] = await Promise.all([
    createIdentityToken(publishableKey, identity),
    createBankAccountToken(publishableKey, `${identity.firstName} ${identity.lastName}`, text(data, "iban")),
  ]);
  return { accountToken, bankAccountToken };
}

async function bankAccountTokens(data: FormData, publishableKey: string): Promise<PayoutTokens> {
  return { bankAccountToken: await createBankAccountToken(publishableKey, text(data, "holder"), text(data, "iban")) };
}

function documentTokens(kind: DocumentKind): BuildTokens {
  return async (data: FormData, publishableKey: string): Promise<PayoutTokens> => {
    const back: File | null = data.get("back") as File | null;
    // Un champ fichier laissé vide donne un fichier de taille nulle.
    return { accountToken: await createDocumentToken(publishableKey, kind, data.get("front") as File, back?.size ? back : undefined) };
  };
}

/** Informations de paiement du vendeur : sans elles, ses articles ne peuvent pas être achetés. */
export function PayoutSetup() {
  const { getToken } = useAuth();
  const [status, setStatus] = useState<PayoutStatus | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState<boolean>(false);
  const [changingBankAccount, setChangingBankAccount] = useState<boolean>(false);

  useEffect(() => {
    getToken()
      .then(getPayoutStatus)
      .then(setStatus)
      .catch((err: Error) => setError(err.message));
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  function submitWith(buildTokens: BuildTokens): (event: FormEvent<HTMLFormElement>) => Promise<void> {
    return async (event: FormEvent<HTMLFormElement>): Promise<void> => {
      event.preventDefault();
      if (!status) return;
      const data: FormData = new FormData(event.currentTarget);
      setError(null);
      setPending(true);
      try {
        const tokens: PayoutTokens = await buildTokens(data, status.publishableKey);
        setStatus(await savePayoutAccount(await getToken(), tokens));
        setChangingBankAccount(false);
      } catch (err) {
        setError(err instanceof Error ? err.message : SAVE_ERROR);
      } finally {
        setPending(false);
      }
    };
  }

  const needsIdentity: boolean = status?.state === "DocumentRequired";
  const submitLabel: string = pending ? "Enregistrement…" : "Enregistrer";

  return (
    <section className="flex flex-col gap-3 rounded-xl border border-black/[.08] p-5 dark:border-white/[.145]">
      <h2 className="text-lg font-semibold">Recevoir l&apos;argent de mes ventes</h2>

      {status?.state === "Ready" && (
        <>
          <p role="status" className="text-sm text-emerald-700 dark:text-emerald-400">
            Votre RIB est enregistré : vos ventes, moins 5 % de commission Collector, arrivent dans votre portefeuille.
          </p>
          {!changingBankAccount && (
            <button type="button" onClick={() => setChangingBankAccount(true)} className="w-fit text-sm underline">
              Changer de RIB
            </button>
          )}
        </>
      )}

      {status?.state === "Verifying" && (
        <p role="status" className="text-sm text-zinc-600 dark:text-zinc-400">
          Vos informations sont en cours de vérification. Vos articles pourront être achetés dès qu&apos;elle sera terminée :
          rechargez cette page dans quelques minutes.
        </p>
      )}

      {(status?.state === "None" || status?.state === "Incomplete") && (
        <>
          <p className="text-sm text-zinc-600 dark:text-zinc-400">
            {status.state === "None"
              ? "Collector encaisse vos ventes, garde 5 % de commission et met le reste dans votre portefeuille. Indiquez qui vous êtes et vers quel compte le virer."
              : "Il manque une information ou l'une d'elles a été refusée. Vérifiez-les et enregistrez à nouveau."}
          </p>
          <form onSubmit={submitWith(fullSetupTokens)} aria-label="Mes informations de paiement" className="flex max-w-md flex-col gap-3">
            <Field label="Prénom" name="firstName" autoComplete="given-name" />
            <Field label="Nom" name="lastName" autoComplete="family-name" />
            <Field label="Date de naissance" name="birthDate" type="date" autoComplete="bday" />
            <Field label="Téléphone" name="phone" type="tel" autoComplete="tel" placeholder="06 12 34 56 78" />
            <Field label="Adresse" name="addressLine" autoComplete="address-line1" />
            <Field label="Code postal" name="postalCode" autoComplete="postal-code" />
            <Field label="Ville" name="city" autoComplete="address-level2" />
            <Field label="IBAN (sur votre RIB)" name="iban" autoComplete="off" placeholder="FR76 …" />
            <label className="flex items-start gap-2 text-sm">
              <input required type="checkbox" name="terms" className="mt-1" />
              <span>
                J&apos;accepte les{" "}
                <a href="https://stripe.com/fr/legal/connect-account" target="_blank" rel="noreferrer" className="underline">
                  conditions du prestataire de paiement
                </a>
                .
              </span>
            </label>
            <button type="submit" disabled={pending} className={BUTTON_CLASS}>
              {submitLabel}
            </button>
          </form>
        </>
      )}

      {changingBankAccount && (
        <form onSubmit={submitWith(bankAccountTokens)} aria-label="Changer de RIB" className="flex max-w-md flex-col gap-3">
          <Field label="Titulaire du compte" name="holder" autoComplete="name" />
          <Field label="Nouvel IBAN" name="iban" autoComplete="off" placeholder="FR76 …" />
          <button type="submit" disabled={pending} className={BUTTON_CLASS}>
            {submitLabel}
          </button>
        </form>
      )}

      {(status?.state === "DocumentRequired" || status?.state === "AddressProofRequired") && (
        <form onSubmit={submitWith(documentTokens(needsIdentity ? "identity" : "address"))} aria-label="Mon justificatif" className="flex max-w-md flex-col gap-3">
          <p className="text-sm text-zinc-600 dark:text-zinc-400">
            {needsIdentity
              ? "Une pièce d'identité est nécessaire pour vous verser l'argent de vos ventes."
              : "Un justificatif de domicile récent est nécessaire pour vous verser l'argent de vos ventes."}{" "}
            Formats : JPG, PNG ou PDF, 10 Mo maximum.
          </p>
          <label className="flex flex-col gap-1 text-sm">
            {needsIdentity ? "Pièce d'identité (recto)" : "Justificatif de domicile"}{" "}
            <input required type="file" name="front" accept=".jpg,.jpeg,.png,.pdf" className={FIELD_CLASS} />
          </label>
          {needsIdentity && (
            <label className="flex flex-col gap-1 text-sm">
              Verso (inutile pour un passeport){" "}
              <input type="file" name="back" accept=".jpg,.jpeg,.png,.pdf" className={FIELD_CLASS} />
            </label>
          )}
          <button type="submit" disabled={pending} className={BUTTON_CLASS}>
            {submitLabel}
          </button>
        </form>
      )}

      {status && status.state !== "Verifying" && (
        <p className="text-xs text-zinc-600 dark:text-zinc-400">
          Ces informations partent chiffrées vers notre prestataire de paiement. Collector ne conserve ni votre IBAN ni vos papiers.
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          {error}
        </p>
      )}
    </section>
  );
}
