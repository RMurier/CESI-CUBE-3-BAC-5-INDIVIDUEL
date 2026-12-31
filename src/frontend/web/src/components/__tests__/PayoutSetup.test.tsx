import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { PayoutSetup } from "../PayoutSetup";
import { useAuth } from "@/lib/auth-context";
import { getPayoutStatus, savePayoutAccount, type PayoutState } from "@/lib/api/orders";
import { createBankAccountToken, createDocumentToken, createIdentityToken } from "@/lib/stripe";

jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/orders", () => ({
  ...jest.requireActual("@/lib/api/orders"),
  getPayoutStatus: jest.fn(),
  savePayoutAccount: jest.fn(),
}));
jest.mock("@/lib/stripe", () => ({
  createIdentityToken: jest.fn(),
  createBankAccountToken: jest.fn(),
  createDocumentToken: jest.fn(),
}));

function givenState(state: PayoutState): void {
  (getPayoutStatus as jest.Mock).mockResolvedValue({ state, publishableKey: "pk_test" });
}

function fill(label: string | RegExp, value: string): void {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

beforeEach(() => {
  jest.resetAllMocks();
  (useAuth as jest.Mock).mockReturnValue({ getToken: async () => "t" });
  (savePayoutAccount as jest.Mock).mockResolvedValue({ state: "Ready", publishableKey: "pk_test" });
  (createIdentityToken as jest.Mock).mockResolvedValue("ct_1");
  (createBankAccountToken as jest.Mock).mockResolvedValue("btok_1");
  (createDocumentToken as jest.Mock).mockResolvedValue("ct_doc");
});

async function submitFullSetup(): Promise<void> {
  const form: HTMLElement = await screen.findByRole("form", { name: "Mes informations de paiement" });
  fill("Prénom", "Jeanne");
  fill("Nom", "Martin");
  fill("Date de naissance", "1990-05-17");
  fill("Téléphone", "06 12 34 56 78");
  fill("Adresse", "1 rue de la Paix");
  fill("Code postal", "75002");
  fill("Ville", "Paris");
  fill(/IBAN/, "FR14 2004 1010 0505 0001 3M02 606");
  fireEvent.submit(form);
}

describe("PayoutSetup", () => {
  it("enregistre identité et RIB sans jamais envoyer autre chose que des jetons à Collector", async () => {
    givenState("None");
    render(<PayoutSetup />);
    await submitFullSetup();

    expect(await screen.findByRole("status")).toHaveTextContent("5 %");
    expect(createIdentityToken).toHaveBeenCalledWith("pk_test", expect.objectContaining({ firstName: "Jeanne", birthDate: "1990-05-17" }));
    expect(createBankAccountToken).toHaveBeenCalledWith("pk_test", "Jeanne Martin", "FR14 2004 1010 0505 0001 3M02 606");
    expect(savePayoutAccount).toHaveBeenCalledWith("t", { accountToken: "ct_1", bankAccountToken: "btok_1" });
  });

  it("affiche le refus du RIB et n'enregistre rien", async () => {
    givenState("None");
    (createBankAccountToken as jest.Mock).mockRejectedValue(new Error("IBAN invalide"));
    render(<PayoutSetup />);
    await submitFullSetup();

    expect(await screen.findByRole("alert")).toHaveTextContent("IBAN invalide");
    expect(savePayoutAccount).not.toHaveBeenCalled();
  });

  it("redemande les informations quand il en manque", async () => {
    givenState("Incomplete");
    render(<PayoutSetup />);
    expect(await screen.findByText(/Il manque une information/)).toBeInTheDocument();
    expect(screen.getByRole("form", { name: "Mes informations de paiement" })).toBeInTheDocument();
  });

  it("patiente pendant la vérification, sans formulaire", async () => {
    givenState("Verifying");
    render(<PayoutSetup />);
    expect(await screen.findByRole("status")).toHaveTextContent("en cours de vérification");
    expect(screen.queryByRole("form")).not.toBeInTheDocument();
  });

  it("permet de changer seulement le RIB une fois prêt", async () => {
    givenState("Ready");
    render(<PayoutSetup />);
    fireEvent.click(await screen.findByRole("button", { name: "Changer de RIB" }));
    fill("Titulaire du compte", "Jeanne Martin");
    fill("Nouvel IBAN", "FR76");
    fireEvent.submit(screen.getByRole("form", { name: "Changer de RIB" }));

    await waitFor(() => expect(savePayoutAccount).toHaveBeenCalledWith("t", { bankAccountToken: "btok_1" }));
    expect(createIdentityToken).not.toHaveBeenCalled();
  });

  it.each([
    ["DocumentRequired", "identity", "Pièce d'identité (recto)"],
    ["AddressProofRequired", "address", "Justificatif de domicile"],
  ] as [PayoutState, string, string][])("envoie le justificatif demandé (%s)", async (state, kind, label) => {
    givenState(state);
    render(<PayoutSetup />);
    const file: File = new File(["x"], "piece.png", { type: "image/png" });
    fireEvent.change(await screen.findByLabelText(label), { target: { files: [file] } });
    fireEvent.submit(screen.getByRole("form", { name: "Mon justificatif" }));
    await waitFor(() => expect(savePayoutAccount).toHaveBeenCalledWith("t", { accountToken: "ct_doc" }));
    expect((createDocumentToken as jest.Mock).mock.calls[0][1]).toBe(kind);
  });

  it("affiche l'erreur si l'état est illisible", async () => {
    (getPayoutStatus as jest.Mock).mockRejectedValue(new Error("KO"));
    render(<PayoutSetup />);
    expect(await screen.findByText("KO")).toBeInTheDocument();
  });
});
