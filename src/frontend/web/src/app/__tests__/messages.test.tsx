import { fireEvent, render, screen, waitFor, type RenderResult } from "@testing-library/react";
import { useEffect } from "react";
import { axe } from "jest-axe";
import MessagesLayout from "../messages/layout";
import { ConversationClient } from "../messages/[id]/ConversationClient";
import { ContactSellerButton } from "@/components/ContactSellerButton";
import { MessagesLink } from "@/components/MessagesLink";
import {
  getConversation,
  getUnreadCount,
  listConversations,
  markConversationRead,
  openConversation,
  sendMessage,
  type Conversation,
} from "@/lib/api/chat";
import { getArticle } from "@/lib/api/catalog";
import { confirmReception, getOrder, type Order } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";

let mockPath: string = "/messages";
const push: jest.Mock = jest.fn();
jest.mock("next/navigation", () => ({ useRouter: () => ({ push }), usePathname: () => mockPath }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/chat");
jest.mock("@/lib/api/catalog", () => ({ ...jest.requireActual("@/lib/api/catalog"), getArticle: jest.fn() }));
jest.mock("@/lib/api/orders", () => ({ ...jest.requireActual("@/lib/api/orders"), getOrder: jest.fn(), confirmReception: jest.fn() }));
jest.mock("@/lib/use-chat-updates", () => ({
  useChatUpdates: (onUpdate: (token: string) => Promise<void>) => {
    useEffect(() => {
      void onUpdate("jeton").catch(() => undefined);
    }, [onUpdate]);
  },
}));

const thread: Conversation = {
  id: "c1",
  articleId: "a1",
  articleTitle: "Game Boy",
  otherName: "Pixel",
  buyerId: "u1",
  sellerId: "u2",
  orderId: null,
  orderStep: null,
  messages: [
    { id: "m1", conversationId: "c1", senderId: "u1", content: "Toujours disponible ?", sentAt: "2026-01-01T10:00:00Z", isDeleted: false, orderStep: null },
    { id: "m2", conversationId: "c1", senderId: "u2", content: "Oui !", sentAt: "2026-01-01T10:01:00Z", isDeleted: false, orderStep: null },
  ],
};

const bought: Order = {
  id: "o1", articleId: "a1", articleTitle: "Game Boy", itemPrice: 50, shippingCost: 10, totalAmount: 60, commissionAmount: 3, status: "Shipped",
  createdAt: "2026-01-01T10:00:00Z", paidAt: "2026-01-01T10:00:00Z", sellerId: "u2", sellerAmount: 47, shippedAt: "2026-01-02T10:00:00Z", receivedAt: null, trackingNumber: null,
};

beforeEach(() => {
  jest.clearAllMocks();
  mockPath = "/messages";
  (getArticle as jest.Mock).mockResolvedValue({ id: "a1", title: "Game Boy", price: 50, photos: [] });
  (useAuth as jest.Mock).mockReturnValue({ auth: { userId: "u1" }, loading: false, getToken: async () => "jeton" });
  (getConversation as jest.Mock).mockResolvedValue(thread);
  (markConversationRead as jest.Mock).mockResolvedValue(undefined);
});

describe("liste des messages", () => {
  it("affiche chaque conversation avec son dernier message et les non lus", async () => {
    (listConversations as jest.Mock).mockResolvedValue([
      { id: "c1", articleTitle: "Game Boy", otherName: "Pixel", lastMessage: "Oui !", lastMessageAt: "2026-01-01T10:01:00Z", unreadCount: 2, orderStep: "Shipped" },
    ]);
    const { container }: RenderResult = render(<MessagesLayout params={Promise.resolve({})}>{null}</MessagesLayout>);
    const link: HTMLElement = await screen.findByRole("link", { name: /Pixel.*Game Boy.*En route.*Oui !.*2 non lus/ });
    expect(link).toHaveAttribute("href", "/messages/c1");
    expect((await axe(container)).violations).toEqual([]);
  });

  it("explique comment commencer quand elle est vide, et affiche une erreur", async () => {
    (listConversations as jest.Mock).mockResolvedValue([]);
    const { unmount }: RenderResult = render(<MessagesLayout params={Promise.resolve({})}>{null}</MessagesLayout>);
    expect(await screen.findByText(/Aucun message pour l/)).toBeInTheDocument();
    unmount();
    (listConversations as jest.Mock).mockRejectedValue(new Error("KO"));
    render(<MessagesLayout params={Promise.resolve({})}>{null}</MessagesLayout>);
    expect(await screen.findByRole("alert")).toHaveTextContent("KO");
  });

  it("renvoie un visiteur vers la connexion", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, loading: false, getToken: jest.fn() });
    (listConversations as jest.Mock).mockResolvedValue([]);
    render(<MessagesLayout params={Promise.resolve({})}>{null}</MessagesLayout>);
    expect(push).toHaveBeenCalledWith("/login");
  });
});

describe("conversation", () => {
  it("affiche le fil et le marque comme lu", async () => {
    const { container }: RenderResult = render(<ConversationClient id="c1" />);
    expect(await screen.findByText("Oui !")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "Game Boy" })).toHaveAttribute("href", "/articles/a1");
    await waitFor(() => expect(markConversationRead).toHaveBeenCalledWith("jeton", "c1", "m2"));
    expect((await axe(container)).violations).toEqual([]);
  });

  it("envoie avec Entrée, pas avec Maj+Entrée", async () => {
    (sendMessage as jest.Mock).mockResolvedValue({});
    render(<ConversationClient id="c1" />);
    const input: HTMLElement = await screen.findByLabelText(/Votre message/);
    fireEvent.change(input, { target: { value: "Je le prends" } });
    fireEvent.keyDown(input, { key: "Enter", shiftKey: true });
    expect(sendMessage).not.toHaveBeenCalled();
    fireEvent.keyDown(input, { key: "Enter" });
    await waitFor(() => expect(sendMessage).toHaveBeenCalledWith("jeton", "c1", "Je le prends"));
    await waitFor(() => expect(input).toHaveValue(""));
  });

  it("garde le texte si l'envoi échoue", async () => {
    (sendMessage as jest.Mock).mockRejectedValue(new Error("Coupure"));
    render(<ConversationClient id="c1" />);
    const input: HTMLElement = await screen.findByLabelText(/Votre message/);
    fireEvent.change(input, { target: { value: "Je le prends" } });
    fireEvent.click(screen.getByRole("button", { name: "Envoyer" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Coupure");
    expect(input).toHaveValue("Je le prends");
  });

  it("montre la livraison dans le fil et permet de confirmer la réception", async () => {
    const step: Conversation["messages"][number] = {
      id: "m3", conversationId: "c1", senderId: "u2", content: "Le colis est parti.", sentAt: "2026-01-02T10:00:00Z", isDeleted: false, orderStep: "Shipped",
    };
    (getConversation as jest.Mock).mockResolvedValue({ ...thread, orderId: "o1", orderStep: "Shipped", messages: [...thread.messages, step] });
    (getOrder as jest.Mock).mockResolvedValue(bought);
    (confirmReception as jest.Mock).mockResolvedValue({ ...bought, status: "Received" });
    const confirm: jest.SpyInstance = jest.spyOn(window, "confirm").mockReturnValue(true);
    const { container }: RenderResult = render(<ConversationClient id="c1" />);
    expect(await screen.findByText("Le colis est parti.")).toBeInTheDocument();
    const button: HTMLElement = await screen.findByRole("button", { name: "J'ai reçu le colis" });
    expect((await axe(container)).violations).toEqual([]);
    fireEvent.click(button);
    expect(await screen.findByText(/Commande terminée/)).toBeInTheDocument();
    expect(confirmReception).toHaveBeenCalledWith("jeton", "o1");
    confirm.mockRestore();
  });

  it("reste lisible quand l'article a été retiré", async () => {
    (getArticle as jest.Mock).mockRejectedValue(new Error("Article introuvable."));
    render(<ConversationClient id="c1" />);
    expect(await screen.findByText("Game Boy")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Game Boy" })).not.toBeInTheDocument();
  });

  it("signale une conversation introuvable", async () => {
    (getConversation as jest.Mock).mockRejectedValue(new Error("Conversation introuvable."));
    render(<ConversationClient id="c9" />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Conversation introuvable.");
  });
});

describe("bouton de l'article et lien du menu", () => {
  it("ouvre la conversation avec le vendeur", async () => {
    (openConversation as jest.Mock).mockResolvedValue("c1");
    render(<ContactSellerButton articleId="a1" />);
    fireEvent.click(screen.getByRole("button", { name: "Envoyer un message au vendeur" }));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/messages/c1"));
  });

  it("affiche le refus du serveur, et envoie un visiteur se connecter", async () => {
    (openConversation as jest.Mock).mockRejectedValue(new Error("C'est votre propre article."));
    const { unmount }: RenderResult = render(<ContactSellerButton articleId="a1" />);
    fireEvent.click(screen.getByRole("button"));
    expect(await screen.findByRole("alert")).toHaveTextContent("C'est votre propre article.");
    unmount();
    (useAuth as jest.Mock).mockReturnValue({ auth: null, getToken: jest.fn() });
    render(<ContactSellerButton articleId="a1" />);
    fireEvent.click(screen.getByRole("button"));
    expect(push).toHaveBeenCalledWith("/login");
  });

  it("montre le nombre de messages non lus dans le menu", async () => {
    (getUnreadCount as jest.Mock).mockResolvedValue(1);
    render(<MessagesLink />);
    expect(await screen.findByRole("link", { name: "Messages 1 non lu" })).toBeInTheDocument();
  });
});
