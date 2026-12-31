import { fireEvent, render, screen, waitFor, type RenderResult } from "@testing-library/react";
import WalletPage from "../portefeuille/page";
import { getWallet, requestPayout, type Wallet } from "@/lib/api/wallet";
import { useAuth } from "@/lib/auth-context";
import { expectNoSeriousViolations } from "@/test/axe";

const push: jest.Mock = jest.fn();
jest.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/components/PayoutSetup", () => ({ PayoutSetup: () => <p>payout-setup</p> }));
jest.mock("@/lib/api/wallet", () => ({ getWallet: jest.fn(), requestPayout: jest.fn() }));

const wallet: Wallet = {
  available: 95,
  pending: 12.5,
  awaitingReception: 47,
  totalEarned: 300,
  sales: [{ orderId: "o1", articleTitle: "Game Boy", amount: 95, paidAt: "2026-12-30T10:00:00Z", status: "Paid" }],
  payouts: [
    { id: "p1", amount: 40, state: "InProgress", createdAt: "2026-12-31T10:00:00Z", expectedAt: "2027-01-02T10:00:00Z" },
    { id: "p2", amount: 30, state: "Failed", createdAt: "2026-12-20T10:00:00Z", expectedAt: "2026-12-22T10:00:00Z" },
    { id: "p3", amount: 20, state: "Paid", createdAt: "2026-12-10T10:00:00Z", expectedAt: "2026-12-12T10:00:00Z" },
  ],
};

function signIn(roles: string[] | null): void {
  (useAuth as jest.Mock).mockReturnValue({ auth: roles && { roles }, loading: false, getToken: async (): Promise<string> => "t" });
}

describe("portefeuille", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    signIn(["Buyer", "Seller"]);
    jest.spyOn(window, "confirm").mockReturnValue(true);
    (getWallet as jest.Mock).mockResolvedValue(wallet);
  });

  it("affiche le solde et les mouvements, du plus récent au plus ancien", async () => {
    const { container }: RenderResult = render(<WalletPage />);
    expect(await screen.findByText("95,00 €")).toBeInTheDocument();
    expect(screen.getByText("12,50 €")).toBeInTheDocument();
    expect(screen.getByText("47,00 €")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Vente : Game Boy" })).toHaveAttribute("href", "/commandes/o1");
    expect(screen.getByText("300,00 €")).toBeInTheDocument();
    const rows: string[] = screen.getAllByRole("listitem").map((row: HTMLElement) => row.textContent ?? "");
    expect(rows[0]).toMatch(/Virement en cours.*Arrivée prévue.*-40,00/);
    expect(rows[1]).toMatch(/Vente : Game Boy.*\+95,00/);
    expect(rows[2]).toMatch(/Virement refusé.*revenu dans votre portefeuille/);
    expect(rows[3]).toMatch(/envoyé sur votre RIB.*-20,00/);
    await expectNoSeriousViolations(container);
  });

  it("vire le solde après confirmation puis recharge le portefeuille", async () => {
    (requestPayout as jest.Mock).mockResolvedValue({ amount: 95 });
    (getWallet as jest.Mock).mockResolvedValueOnce(wallet).mockResolvedValue({ ...wallet, available: 0 });
    render(<WalletPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Virer vers mon RIB" }));
    expect(await screen.findByRole("status")).toHaveTextContent("Virement de 95,00 € lancé");
    expect(window.confirm).toHaveBeenCalledWith(expect.stringContaining("95,00"));
    expect(requestPayout).toHaveBeenCalledWith("t");
    await waitFor(() => expect(screen.getByRole("button", { name: "Virer vers mon RIB" })).toBeDisabled());
  });

  it("ne vire rien sans confirmation", async () => {
    (window.confirm as jest.Mock).mockReturnValue(false);
    render(<WalletPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Virer vers mon RIB" }));
    expect(requestPayout).not.toHaveBeenCalled();
  });

  it("affiche la raison d'un refus, relit le solde et laisse réessayer", async () => {
    (requestPayout as jest.Mock).mockRejectedValue(new Error("Le virement a été refusé."));
    render(<WalletPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Virer vers mon RIB" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Le virement a été refusé.");
    await waitFor(() => expect(screen.getByRole("button", { name: "Virer vers mon RIB" })).toBeEnabled());
    expect(getWallet).toHaveBeenCalledTimes(2);
  });

  it("garde le formulaire du RIB si le solde est indisponible", async () => {
    (getWallet as jest.Mock).mockRejectedValue(new Error("Le service de paiement ne répond pas."));
    render(<WalletPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("ne répond pas");
    expect(screen.getByText("payout-setup")).toBeInTheDocument();
  });

  it("est réservé aux vendeurs connectés", () => {
    signIn(["Buyer"]);
    const { unmount }: RenderResult = render(<WalletPage />);
    expect(screen.getByText(/réservé aux vendeurs/)).toBeInTheDocument();
    unmount();
    signIn(null);
    render(<WalletPage />);
    expect(push).toHaveBeenCalledWith("/login");
    expect(getWallet).not.toHaveBeenCalled();
  });
});
