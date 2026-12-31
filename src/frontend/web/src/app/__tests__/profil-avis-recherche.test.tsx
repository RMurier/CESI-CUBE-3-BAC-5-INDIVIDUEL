import { fireEvent, render, screen, waitFor, type RenderResult } from "@testing-library/react";
import CataloguePage from "../page";
import LegalNoticePage from "../mentions-legales/page";
import ForgotPasswordPage from "../mot-de-passe-oublie/page";
import NewPasswordPage from "../nouveau-mot-de-passe/page";
import { ProfilePanel } from "@/components/ProfilePanel";
import { RateOrder } from "@/components/RateOrder";
import { askPasswordReset, changeDisplayName, changePassword, resetPassword } from "@/lib/api/account";
import { listCategories, listPublishedArticles } from "@/lib/api/catalog";
import { getReview, rateOrder, type Order } from "@/lib/api/orders";
import { expectNoSeriousViolations } from "@/test/axe";

const updateSession: jest.Mock = jest.fn();
const mockAuth: Record<string, unknown> = { auth: { userId: "u1", displayName: "Camille" }, loading: false, getToken: async () => "t", updateSession };
jest.mock("@/lib/auth-context", () => ({ useAuth: () => mockAuth }));
jest.mock("@/lib/api/account");
jest.mock("@/lib/api/orders", () => ({ ...jest.requireActual("@/lib/api/orders"), getReview: jest.fn(), rateOrder: jest.fn() }));
jest.mock("@/lib/api/catalog", () => ({
  ...jest.requireActual("@/lib/api/catalog"),
  listPublishedArticles: jest.fn(),
  listCategories: jest.fn(),
  getCommissionRate: jest.fn(async () => 0.05),
  listMyShops: jest.fn(async () => []),
}));

function type(label: RegExp, value: string): void {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

beforeEach(() => jest.clearAllMocks());

describe("mot de passe oublié", () => {
  it("envoie un lien sans dire si le compte existe, ou montre l'erreur", async () => {
    (askPasswordReset as jest.Mock).mockRejectedValueOnce(new Error("Trop d'essais")).mockResolvedValueOnce(undefined);
    const { container }: RenderResult = render(<ForgotPasswordPage />);
    await expectNoSeriousViolations(container);
    type(/Email/, "a@b.fr");
    fireEvent.click(screen.getByRole("button", { name: "Recevoir un lien" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Trop d'essais");
    fireEvent.click(screen.getByRole("button", { name: "Recevoir un lien" }));
    expect(await screen.findByRole("status")).toHaveTextContent("Si un compte existe");
  });

  it("prend le jeton de l'adresse, l'en retire, puis change le mot de passe", async () => {
    window.history.replaceState(null, "", "/nouveau-mot-de-passe#jeton-secret");
    (resetPassword as jest.Mock).mockRejectedValueOnce(new Error("Ce lien n'est plus valable.")).mockResolvedValueOnce(undefined);
    const { container }: RenderResult = render(<NewPasswordPage />);
    await expectNoSeriousViolations(container);
    expect(window.location.hash).toBe("");
    type(/Nouveau mot de passe/, "nouveau-secret");
    fireEvent.click(screen.getByRole("button", { name: "Changer mon mot de passe" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("plus valable");
    fireEvent.click(screen.getByRole("button", { name: "Changer mon mot de passe" }));
    expect(await screen.findByRole("link", { name: "Se connecter" })).toHaveAttribute("href", "/login");
    expect(resetPassword).toHaveBeenLastCalledWith("jeton-secret", "nouveau-secret");
  });
});

describe("profil", () => {
  it("change le nom et renouvelle le jeton", async () => {
    (changeDisplayName as jest.Mock).mockRejectedValueOnce(new Error("Nom refusé")).mockResolvedValueOnce("Sacha");
    render(<ProfilePanel />);
    type(/Nom affiché/, "Sacha");
    fireEvent.click(screen.getByRole("button", { name: "Enregistrer" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Nom refusé");
    fireEvent.click(screen.getByRole("button", { name: "Enregistrer" }));
    expect(await screen.findByRole("status")).toHaveTextContent("Nom enregistré.");
    expect(updateSession).toHaveBeenCalledWith({ displayName: "Sacha", token: "" });
  });

  it("change le mot de passe et garde cet appareil connecté", async () => {
    (changePassword as jest.Mock).mockResolvedValue({ accessToken: "a2", refreshToken: "r2" });
    render(<ProfilePanel />);
    type(/Mot de passe actuel/, "ancien");
    type(/Nouveau mot de passe/, "nouveau-secret");
    fireEvent.submit(screen.getByRole("form", { name: "Changer mon mot de passe", hidden: true }));
    await waitFor(() => expect(updateSession).toHaveBeenCalledWith({ token: "a2", refreshToken: "r2" }));
    expect(changePassword).toHaveBeenCalledWith("t", "ancien", "nouveau-secret");
  });
});

describe("note", () => {
  const order: Order = {
    id: "o1", articleId: "a1", articleTitle: "Game Boy", itemPrice: 50, shippingCost: 10, totalAmount: 60, commissionAmount: 2.5, status: "Received",
    createdAt: "", paidAt: "x", sellerId: "u2", sellerAmount: 47.5, shippedAt: "x", receivedAt: "x", trackingNumber: "COL0000000001",
  };

  it("se donne après réception, une seule fois", async () => {
    (getReview as jest.Mock).mockResolvedValue({ mine: null, other: { average: null, count: 0 } });
    (rateOrder as jest.Mock).mockRejectedValueOnce(new Error("Coupure")).mockResolvedValueOnce({ mine: 4, other: { average: 4, count: 1 } });
    const { container }: RenderResult = render(<RateOrder order={order} isSeller={false} />);
    const star: HTMLElement = await screen.findByRole("button", { name: "4 sur 5" });
    await expectNoSeriousViolations(container);
    fireEvent.click(star);
    expect(await screen.findByRole("alert")).toHaveTextContent("Coupure");
    fireEvent.click(star);
    expect(await screen.findByRole("status")).toHaveTextContent("Vous avez donné 4/5");
    expect(rateOrder).toHaveBeenLastCalledWith("t", "o1", 4);
    expect(screen.queryByRole("button", { name: "4 sur 5" })).not.toBeInTheDocument();
  });

  it("n'est pas proposée avant la réception, la réputation si", async () => {
    (getReview as jest.Mock).mockResolvedValue({ mine: null, other: { average: 4.5, count: 2 } });
    render(<RateOrder order={{ ...order, status: "Shipped" }} isSeller />);
    expect(await screen.findByText(/4,5\/5/)).toHaveTextContent("(2 notes)");
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });
});

describe("recherche dans le catalogue", () => {
  it("cumule texte, prix et catégorie, puis efface tout", async () => {
    (listCategories as jest.Mock).mockResolvedValue([{ id: "c1", name: "Consoles", createdAt: "" }]);
    (listPublishedArticles as jest.Mock).mockResolvedValue([]);
    render(<CataloguePage />);
    expect(await screen.findByText(/Aucun article en ligne/)).toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Consoles" }));
    type(/Rechercher/, "game boy");
    type(/Prix min/, "10");
    type(/Prix max/, "80");
    await waitFor(() =>
      expect(listPublishedArticles).toHaveBeenLastCalledWith({ categoryId: "c1", q: "game boy", minPrice: "10", maxPrice: "80" }),
    );
    fireEvent.click(await screen.findByRole("button", { name: "Effacer les filtres" }));
    await waitFor(() => expect(listPublishedArticles).toHaveBeenLastCalledWith({ categoryId: "", q: "", minPrice: "", maxPrice: "" }));
  });
});

it("les mentions légales donnent un contact et l'hébergeur", async () => {
  const { container }: RenderResult = render(<LegalNoticePage />);
  expect(screen.getByRole("link", { name: /@/ })).toHaveAttribute("href", expect.stringContaining("mailto:"));
  expect(screen.getByText(/Hostinger/, { selector: "p" })).toBeInTheDocument();
  await expectNoSeriousViolations(container);
});
