import { loadStripe } from "@stripe/stripe-js/pure";
import { createBankAccountToken, createDocumentToken, createIdentityToken, getStripe, toInternationalPhone } from "../stripe";

jest.mock("@stripe/stripe-js/pure", () => ({ loadStripe: jest.fn() }));

const loadStripeMock = loadStripe as unknown as jest.Mock;
const createToken = jest.fn();

beforeEach(() => {
  createToken.mockReset().mockResolvedValue({ token: { id: "tok_1" } });
  loadStripeMock.mockReset().mockResolvedValue({ createToken });
});

describe("jetons Stripe", () => {
  it("met les numéros français au format international", () => {
    expect(toInternationalPhone("06 12 34 56 78")).toBe("+33612345678");
    expect(toInternationalPhone("+33 6 12 34 56 78")).toBe("+33612345678");
    expect(toInternationalPhone("0033612345678")).toBe("+33612345678");
  });

  it("transforme l'identité en jeton, avec la date de naissance décomposée", async () => {
    await expect(
      createIdentityToken("pk_a", {
        firstName: " Jeanne ", lastName: "Martin", birthDate: "1990-05-17", phone: "0612345678",
        addressLine: "1 rue de la Paix", postalCode: "75002", city: "Paris",
      }),
    ).resolves.toBe("tok_1");
    const [type, data] = createToken.mock.calls[0];
    expect(type).toBe("account");
    expect(data.individual).toMatchObject({ first_name: "Jeanne", dob: { day: 17, month: 5, year: 1990 }, phone: "+33612345678" });
    expect(data.tos_shown_and_accepted).toBe(true);
  });

  it("nettoie l'IBAN et en déduit le pays", async () => {
    await createBankAccountToken("pk_a", "Jeanne Martin", "fr14 2004 1010 0505 0001 3m02 606");
    expect(createToken).toHaveBeenCalledWith(
      "bank_account",
      expect.objectContaining({ country: "FR", currency: "eur", account_number: "FR1420041010050500013M02606" }),
    );
  });

  it("remonte le message de refus", async () => {
    createToken.mockResolvedValue({ error: { message: "IBAN invalide" } });
    await expect(createBankAccountToken("pk_a", "J", "FR00")).rejects.toThrow("IBAN invalide");
  });

  it("envoie la pièce d'identité à Stripe puis la rattache par un jeton", async () => {
    const fetchMock = jest.fn().mockResolvedValue({ ok: true, json: async () => ({ id: "file_1" }) });
    global.fetch = fetchMock as unknown as typeof fetch;
    await createDocumentToken("pk_a", "identity", new File(["x"], "recto.png"), new File(["x"], "verso.png"));
    expect(fetchMock.mock.calls[0][0]).toBe("https://uploads.stripe.com/v1/files");
    expect(createToken.mock.calls[0][1].individual.verification.document).toEqual({ front: "file_1", back: "file_1" });
    await createDocumentToken("pk_a", "address", new File(["x"], "facture.pdf"));
    expect(createToken.mock.calls[1][1].individual.verification.additional_document).toEqual({ front: "file_1" });

    fetchMock.mockResolvedValue({ ok: false });
    await expect(createDocumentToken("pk_a", "identity", new File(["x"], "cni.png"))).rejects.toThrow("n'a pas pu être envoyé");
  });

  it("réessaie de charger Stripe après un échec réseau", async () => {
    loadStripeMock.mockRejectedValueOnce(new Error("réseau"));
    await expect(getStripe("pk_b")).rejects.toThrow("réseau");
    await expect(getStripe("pk_b")).resolves.toBeDefined();
    expect(loadStripe).toHaveBeenCalledTimes(2);
  });
});
