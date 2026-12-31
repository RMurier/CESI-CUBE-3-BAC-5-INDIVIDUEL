import { fireEvent, render, screen, waitFor, type RenderResult } from "@testing-library/react";
import { useEffect } from "react";
import { axe } from "jest-axe";
import MessagesPage from "../messages/page";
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
import { useAuth } from "@/lib/auth-context";

const push: jest.Mock = jest.fn();
jest.mock("next/navigation", () => ({ useRouter: () => ({ push }), usePathname: () => "/" }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/chat");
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
  messages: [
    { id: "m1", conversationId: "c1", senderId: "u1", content: "Toujours disponible ?", sentAt: "2026-01-01T10:00:00Z", isDeleted: false },
    { id: "m2", conversationId: "c1", senderId: "u2", content: "Oui !", sentAt: "2026-01-01T10:01:00Z", isDeleted: false },
  ],
};

beforeEach(() => {
  jest.clearAllMocks();
  (useAuth as jest.Mock).mockReturnValue({ auth: { userId: "u1" }, loading: false, getToken: async () => "jeton" });
  (getConversation as jest.Mock).mockResolvedValue(thread);
  (markConversationRead as jest.Mock).mockResolvedValue(undefined);
});

describe("liste des messages", () => {
  it("affiche chaque conversation avec son dernier message et les non lus", async () => {
    (listConversations as jest.Mock).mockResolvedValue([
      { id: "c1", articleTitle: "Game Boy", otherName: "Pixel", lastMessage: "Oui !", lastMessageAt: "2026-01-01T10:01:00Z", unreadCount: 2 },
    ]);
    const { container }: RenderResult = render(<MessagesPage />);
    const link: HTMLElement = await screen.findByRole("link", { name: /Pixel.*Game Boy.*Oui !.*2 non lus/ });
    expect(link).toHaveAttribute("href", "/messages/c1");
    expect((await axe(container)).violations).toEqual([]);
  });

  it("explique comment commencer quand elle est vide, et affiche une erreur", async () => {
    (listConversations as jest.Mock).mockResolvedValue([]);
    const { unmount }: RenderResult = render(<MessagesPage />);
    expect(await screen.findByText(/Aucun message pour l/)).toBeInTheDocument();
    unmount();
    (listConversations as jest.Mock).mockRejectedValue(new Error("KO"));
    render(<MessagesPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("KO");
  });

  it("renvoie un visiteur vers la connexion", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, loading: false, getToken: jest.fn() });
    (listConversations as jest.Mock).mockResolvedValue([]);
    render(<MessagesPage />);
    expect(push).toHaveBeenCalledWith("/login");
  });
});

describe("conversation", () => {
  it("affiche le fil et le marque comme lu", async () => {
    const { container }: RenderResult = render(<ConversationClient id="c1" />);
    expect(await screen.findByText("Oui !")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Game Boy" })).toHaveAttribute("href", "/articles/a1");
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
