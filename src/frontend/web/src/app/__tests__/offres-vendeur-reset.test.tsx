import { fireEvent, render, screen, waitFor, type RenderResult } from "@testing-library/react";
import { SellerClient } from "../vendeurs/[id]/SellerClient";
import SellerPage from "../vendeurs/[id]/page";
import { DataResetPanel } from "@/components/DataResetPanel";
import { OfferPanel } from "@/components/OfferPanel";
import { isDataResetEnabled, resetAllData } from "@/lib/api/admin";
import { getSellerProfile, type Article, type SellerProfile } from "@/lib/api/catalog";
import type { Conversation } from "@/lib/api/chat";
import { answerOffer, getLatestOffer, makeOffer, type Offer } from "@/lib/api/offers";
import { expectNoSeriousViolations } from "@/test/axe";

jest.mock("next/navigation", () => ({ useRouter: () => ({ push: jest.fn() }) }));
jest.mock("@/lib/auth-context", () => ({ useAuth: () => ({ auth: { userId: "u1" }, loading: false, getToken: async () => "t" }) }));
jest.mock("@/lib/api/offers");
jest.mock("@/lib/api/admin");
jest.mock("@/lib/api/catalog", () => ({ ...jest.requireActual("@/lib/api/catalog"), getSellerProfile: jest.fn() }));

const article: Article = {
  id: "a1", shopId: "s1", title: "Game Boy", description: "d", price: 100, shippingCost: 5, categoryId: null, status: 1, rejectionReason: null,
  submittedAt: "2026-01-01T10:00:00Z", publishedAt: "2026-01-01T10:00:00Z", photos: [{ id: "p1" }],
};
const conversation: Conversation = {
  id: "c1", articleId: "a1", articleTitle: "Game Boy", otherName: "Camille", buyerId: "u1", sellerId: "u2", orderId: null, orderStep: null, messages: [],
};
const offer: Offer = { id: "o1", amount: 70, status: "Pending", mine: true, createdAt: "" };

beforeEach(() => jest.clearAllMocks());

describe("offres dans la conversation", () => {
  it("l'acheteur achète ou propose un prix, et voit un refus du serveur", async () => {
    (getLatestOffer as jest.Mock).mockResolvedValue(null);
    (makeOffer as jest.Mock).mockRejectedValueOnce(new Error("Trop bas")).mockResolvedValueOnce(offer);
    const { container }: RenderResult = render(<OfferPanel article={article} conversation={conversation} isSeller={false} />);
    expect(screen.getByRole("button", { name: "Acheter" })).toBeInTheDocument();
    await expectNoSeriousViolations(container);
    fireEvent.change(screen.getByLabelText(/Proposer un prix/), { target: { value: "70" } });
    fireEvent.click(screen.getByRole("button", { name: "Faire une offre" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Trop bas");
    fireEvent.click(screen.getByRole("button", { name: "Faire une offre" }));
    expect(await screen.findByRole("status")).toHaveTextContent(/Vous avez proposé 70,00.*En attente/);
    expect(makeOffer).toHaveBeenLastCalledWith("t", "a1", "u1", 70);
  });

  it("le vendeur accepte l'offre reçue", async () => {
    (getLatestOffer as jest.Mock).mockResolvedValue({ ...offer, mine: false });
    (answerOffer as jest.Mock).mockResolvedValue({ ...offer, mine: false, status: "Accepted" });
    render(<OfferPanel article={article} conversation={conversation} isSeller />);
    expect(await screen.findByText(/Camille propose 70,00/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Acheter" })).not.toBeInTheDocument();
    expect(screen.getByLabelText(/Proposer un autre prix/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Accepter" }));
    expect(await screen.findByText(/Prix accepté : 70,00/)).toBeInTheDocument();
    expect(answerOffer).toHaveBeenCalledWith("t", "o1", "accept");
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });

  it("une offre refusée peut être suivie d'une autre", async () => {
    (getLatestOffer as jest.Mock).mockResolvedValue({ ...offer, mine: false });
    (answerOffer as jest.Mock).mockResolvedValue({ ...offer, mine: false, status: "Refused" });
    render(<OfferPanel article={article} conversation={conversation} isSeller={false} />);
    fireEvent.click(await screen.findByRole("button", { name: "Refuser" }));
    expect(await screen.findByText(/70,00.*a été refusée/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Faire une offre" })).toBeInTheDocument();
  });

  it("le vendeur ne voit rien sans offre", async () => {
    (getLatestOffer as jest.Mock).mockResolvedValue(null);
    const { container }: RenderResult = render(<OfferPanel article={article} conversation={conversation} isSeller />);
    await waitFor(() => expect(getLatestOffer).toHaveBeenCalled());
    expect(container).toBeEmptyDOMElement();
  });
});

describe("page du vendeur", () => {
  const seller: SellerProfile = {
    id: "u2", name: "Camille", sellerSince: "2026-01-15T10:00:00Z", soldCount: 2, reputation: { average: 4.5, count: 2 },
    reviews: [
      { rating: 5, articleTitle: "Vinyle", createdAt: "2026-02-01T10:00:00Z" },
      { rating: 4, articleTitle: null, createdAt: "2026-02-02T10:00:00Z" },
    ],
    articles: [article],
  };

  it("montre ses articles et ses avis", async () => {
    (getSellerProfile as jest.Mock).mockResolvedValue(seller);
    const { container }: RenderResult = render(<SellerClient id="u2" />);
    expect(await screen.findByRole("heading", { name: "Camille" })).toBeInTheDocument();
    expect(screen.getByText(/janvier 2026, 2 ventes/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Game Boy/ })).toHaveAttribute("href", "/articles/a1");
    expect(screen.getByText(/Vinyle/)).toBeInTheDocument();
    expect(screen.getByText(/En tant qu'acheteur/)).toBeInTheDocument();
    await expectNoSeriousViolations(container);
  });

  it("le dit quand il n'y a rien, ou plus de vendeur", async () => {
    (getSellerProfile as jest.Mock).mockResolvedValueOnce({ ...seller, soldCount: 1, articles: [], reviews: [] });
    const { unmount }: RenderResult = render(await SellerPage({ params: Promise.resolve({ id: "u2" }) } as never));
    expect(await screen.findByText("Rien en vente pour le moment.")).toBeInTheDocument();
    expect(screen.getByText("Pas encore d'avis.")).toBeInTheDocument();
    unmount();
    (getSellerProfile as jest.Mock).mockRejectedValueOnce(new Error("Ce vendeur n'existe pas"));
    render(<SellerClient id="x" />);
    expect(await screen.findByRole("alert")).toHaveTextContent("n'existe pas");
  });
});

describe("tout effacer", () => {
  it("n'apparaît pas hors de dev", async () => {
    (isDataResetEnabled as jest.Mock).mockResolvedValue(false);
    const { container }: RenderResult = render(<DataResetPanel />);
    await waitFor(() => expect(isDataResetEnabled).toHaveBeenCalled());
    expect(container).toBeEmptyDOMElement();
  });

  it("demande de taper le mot exact", async () => {
    (isDataResetEnabled as jest.Mock).mockResolvedValue(true);
    (resetAllData as jest.Mock).mockRejectedValueOnce(new Error("Refusé")).mockResolvedValueOnce({ deletedUsers: 3 });
    render(<DataResetPanel />);
    const button: HTMLElement = await screen.findByRole("button", { name: "Effacer toutes les données" });
    expect(button).toBeDisabled();
    fireEvent.change(screen.getByLabelText(/Tapez SUPPRIMER/), { target: { value: "SUPPRIMER" } });
    fireEvent.click(button);
    expect(await screen.findByRole("alert")).toHaveTextContent("Refusé");
    fireEvent.click(button);
    expect(await screen.findByRole("status")).toHaveTextContent("3 compte(s)");
    expect(resetAllData).toHaveBeenLastCalledWith("t", "SUPPRIMER");
  });
});
