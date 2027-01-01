import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import OrdersPage from "../commandes/page";
import { OrderDetailClient } from "../commandes/[id]/OrderDetailClient";
import { BuyButton } from "@/components/BuyButton";
import { useAuth } from "@/lib/auth-context";
import { confirmReception, confirmShipping, createOrder, getOrder, listMyOrders, listMySales, type Order } from "@/lib/api/orders";

const push = jest.fn();
jest.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
jest.mock("@/components/CardPayment", () => ({
  CardPayment: ({ onPaid }: { onPaid: () => void }) => <button onClick={onPaid}>payer-ici</button>,
}));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/orders", () => ({
  ...jest.requireActual("@/lib/api/orders"),
  getOrder: jest.fn(),
  listMyOrders: jest.fn(),
  listMySales: jest.fn(),
  confirmShipping: jest.fn(),
  confirmReception: jest.fn(),
  createOrder: jest.fn(),
}));

const order: Order = {
  id: "o1",
  articleId: "a1",
  articleTitle: "Poster dédicacé",
  itemPrice: 100,
  shippingCost: 10,
  totalAmount: 110,
  commissionAmount: 5.5,
  status: "Paid",
  createdAt: "2026-01-01T10:00:00Z",
  paidAt: "2026-01-01T10:05:00Z",
  sellerId: "u2",
  sellerAmount: 94.5,
  shippedAt: null,
  receivedAt: null, trackingNumber: null,
};
const signedIn = { auth: { token: "t", userId: "u1" }, loading: false, getToken: async () => "t" };

describe("commandes", () => {
  it("la liste affiche les commandes de l'acheteur", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedIn);
    (listMyOrders as jest.Mock).mockResolvedValue([order]);
    (listMySales as jest.Mock).mockResolvedValue([{ ...order, id: "o2", articleTitle: "Game Boy", status: "Shipped" }]);
    render(<OrdersPage />);
    expect(await screen.findByRole("link", { name: /Poster dédicacé.*110,00.*Payée/ })).toHaveAttribute("href", "/commandes/o1");
    expect(screen.getByRole("link", { name: /Game Boy.*94,50.*Colis envoyé/ })).toHaveAttribute("href", "/commandes/o2");
  });

  it("demande de se connecter sans session", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, loading: false, getToken: jest.fn() });
    render(<OrdersPage />);
    expect(screen.getByText(/Connectez-vous/)).toBeInTheDocument();
  });

  it("le détail affiche le statut confirmé par le serveur", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedIn);
    (getOrder as jest.Mock).mockResolvedValue(order);
    render(<OrderDetailClient id="o1" />);
    expect(await screen.findByRole("status")).toHaveTextContent("Payée");
  });

  it("le détail fait payer sur place, puis attend la confirmation du serveur", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedIn);
    (getOrder as jest.Mock).mockResolvedValue({ ...order, status: "Pending", paidAt: null });
    render(<OrderDetailClient id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "payer-ici" }));
    expect(screen.getByRole("status")).toHaveTextContent("confirmation du paiement en cours");
    expect(screen.queryByRole("button", { name: "payer-ici" })).not.toBeInTheDocument();
  });
});

describe("envoi et réception", () => {
  beforeEach(() => {
    (useAuth as jest.Mock).mockReturnValue(signedIn);
    jest.spyOn(window, "confirm").mockReturnValue(true);
  });

  it("le vendeur confirme l'envoi et voit ce qu'il recevra, sans les frais de port", async () => {
    (getOrder as jest.Mock).mockResolvedValue({ ...order, sellerId: "u1" });
    (confirmShipping as jest.Mock).mockResolvedValue({ ...order, sellerId: "u1", status: "Shipped" });
    render(<OrderDetailClient id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "J'ai envoyé le colis" }));
    expect(await screen.findByText(/En attente de la réception/)).toBeInTheDocument();
    expect(screen.getByText("94,50 €")).toBeInTheDocument();
    expect(screen.queryByText("Frais de port")).not.toBeInTheDocument();
  });

  it("l'acheteur confirme la réception", async () => {
    (getOrder as jest.Mock).mockResolvedValue({ ...order, status: "Shipped" });
    (confirmReception as jest.Mock).mockResolvedValue({ ...order, status: "Received" });
    render(<OrderDetailClient id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "J'ai reçu le colis" }));
    expect(await screen.findByText(/Commande terminée/)).toBeInTheDocument();
  });

  it("ne confirme rien sans accord, et affiche un échec", async () => {
    (getOrder as jest.Mock).mockResolvedValue({ ...order, status: "Shipped" });
    (confirmReception as jest.Mock).mockReset().mockRejectedValue(new Error("Coupure"));
    (window.confirm as jest.Mock).mockReturnValueOnce(false);
    render(<OrderDetailClient id="o1" />);
    const button: HTMLElement = await screen.findByRole("button", { name: "J'ai reçu le colis" });
    fireEvent.click(button);
    expect(confirmReception).not.toHaveBeenCalled();
    fireEvent.click(button);
    expect(await screen.findByRole("alert")).toHaveTextContent("Coupure");
  });
});

describe("BuyButton", () => {
  it("propose la connexion à un visiteur", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, getToken: jest.fn() });
    render(<BuyButton articleId="a1" />);
    expect(screen.getByText(/Connectez-vous/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Acheter" })).not.toBeInTheDocument();
  });

  it("affiche le bouton Acheter à un utilisateur connecté", () => {
    (useAuth as jest.Mock).mockReturnValue(signedIn);
    render(<BuyButton articleId="a1" />);
    expect(screen.getByRole("button", { name: "Acheter" })).toBeInTheDocument();
  });

  it("mène à la page de la commande, sans quitter le site", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedIn);
    (createOrder as jest.Mock).mockResolvedValue({ orderId: "o9" });
    render(<BuyButton articleId="a1" />);
    fireEvent.click(screen.getByRole("button", { name: "Acheter" }));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/commandes/o9"));
  });
});
