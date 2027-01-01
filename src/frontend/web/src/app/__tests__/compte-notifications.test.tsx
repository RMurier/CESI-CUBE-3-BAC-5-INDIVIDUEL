import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { expectNoSeriousViolations } from "@/test/axe";
import AccountPage from "../compte/page";
import NotificationsPage from "../notifications/page";
import { useAuth } from "@/lib/auth-context";
import { deleteMyAccount, exportMyData } from "@/lib/api/personal-data";
import { getPreferences, listNotifications, listSubscriptions, markRead, savePreferences, subscribe, unsubscribe } from "@/lib/api/notification";

const push = jest.fn();
jest.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/orders", () => ({ getMyReputation: jest.fn(async () => ({ average: 4.5, count: 2 })) }));
jest.mock("@/lib/api/personal-data", () => ({ deleteMyAccount: jest.fn(), exportMyData: jest.fn() }));
jest.mock("@/lib/api/notification", () => ({
  listNotifications: jest.fn(),
  getPreferences: jest.fn(),
  savePreferences: jest.fn(),
  markRead: jest.fn(),
  subscribe: jest.fn(),
  listSubscriptions: jest.fn(),
  unsubscribe: jest.fn(),
}));

const preferences = { interests: { onSite: true, email: "Immediate" }, offers: { onSite: true, email: "Immediate" } };
const buyer = { token: "t", userId: "u1", email: "a@b.c", displayName: "Alice", roles: ["Buyer"] };
const seller = { ...buyer, roles: ["Buyer", "Seller"] };

beforeEach(() => {
  push.mockReset();
  localStorage.clear();
  jest.clearAllMocks();
  (listSubscriptions as jest.Mock).mockResolvedValue([]);
  (getPreferences as jest.Mock).mockResolvedValue(preferences);
});

describe("AccountPage", () => {
  it("redirige vers /login sans session", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, loading: false });
    render(<AccountPage />);
    expect(push).toHaveBeenCalledWith("/login");
  });

  it("affiche chargement tant que loading", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, loading: true });
    render(<AccountPage />);
    expect(screen.getByText("Chargement…")).toBeInTheDocument();
    expect(push).not.toHaveBeenCalled();
  });

  it("permet de devenir vendeur et gère l'échec", async () => {
    const becomeSeller = jest.fn().mockRejectedValueOnce(new Error("Non")).mockRejectedValueOnce("x").mockResolvedValue(undefined);
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t", becomeSeller });
    render(<AccountPage />);
    const btn = screen.getByRole("button", { name: "Devenir vendeur" });
    fireEvent.click(btn);
    expect(await screen.findByText("Non")).toBeInTheDocument();
    fireEvent.click(btn);
    expect(await screen.findByText("Impossible de devenir vendeur.")).toBeInTheDocument();
    fireEvent.click(btn);
    await waitFor(() => expect(becomeSeller).toHaveBeenCalledTimes(3));
  });

  it("mène le vendeur à ses articles et à son portefeuille", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: seller, loading: false, getToken: async () => "t" });
    const { container } = render(<AccountPage />);
    expect(screen.getByRole("link", { name: "Mes articles" })).toHaveAttribute("href", "/mes-articles");
    expect(screen.getByRole("link", { name: "Mon portefeuille" })).toHaveAttribute("href", "/portefeuille");
    expect(container).not.toHaveTextContent(/boutique/i);
  });

  it("télécharge ses données, ou explique l'échec", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t" });
    URL.createObjectURL = jest.fn(() => "blob:x");
    URL.revokeObjectURL = jest.fn();
    const click: jest.SpyInstance = jest.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
    (exportMyData as jest.Mock).mockResolvedValueOnce({ compte: {} }).mockRejectedValueOnce(new Error("Export KO"));
    render(<AccountPage />);
    fireEvent.click(screen.getByRole("button", { name: "Télécharger mes données" }));
    await waitFor(() => expect(click).toHaveBeenCalledTimes(1));
    fireEvent.click(await screen.findByRole("button", { name: "Télécharger mes données" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Export KO");
    click.mockRestore();
  });

  it("supprime le compte après confirmation et mot de passe", async () => {
    const logout: jest.Mock = jest.fn();
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t", logout });
    (deleteMyAccount as jest.Mock).mockRejectedValueOnce(new Error("Mot de passe incorrect.")).mockResolvedValueOnce(undefined);
    const alert: jest.SpyInstance = jest.spyOn(window, "alert").mockImplementation(() => undefined);
    const confirm: jest.SpyInstance = jest.spyOn(window, "confirm").mockReturnValueOnce(false).mockReturnValue(true);
    render(<AccountPage />);
    fireEvent.change(screen.getByLabelText(/Votre mot de passe/), { target: { value: "secret" } });
    const form: HTMLElement = screen.getByRole("form", { name: "Supprimer mon compte", hidden: true });
    fireEvent.submit(form);
    expect(deleteMyAccount).not.toHaveBeenCalled();
    fireEvent.submit(form);
    expect(await screen.findByText("Mot de passe incorrect.")).toBeInTheDocument();
    expect(logout).not.toHaveBeenCalled();
    fireEvent.submit(form);
    await waitFor(() => expect(logout).toHaveBeenCalled());
    expect(deleteMyAccount).toHaveBeenLastCalledWith("t", "secret");
    expect(alert).toHaveBeenCalledTimes(1);
    alert.mockRestore();
    confirm.mockRestore();
  });
});

describe("NotificationsPage", () => {
  const notif = (id: string, read: boolean) => ({ id, userId: "u1", message: `msg-${id}`, read, createdAt: "2026-01-01T10:00:00Z" });

  it("redirige sans session / chargement", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, loading: false });
    render(<NotificationsPage />);
    expect(push).toHaveBeenCalledWith("/login");
    expect(screen.getByText("Chargement…")).toBeInTheDocument();
  });

  it("liste les notifications et marque comme lue", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t" });
    (listNotifications as jest.Mock).mockResolvedValue([notif("1", false), notif("2", true)]);
    (markRead as jest.Mock).mockResolvedValue(undefined);
    render(<NotificationsPage />);
    expect(await screen.findByText("msg-1")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Marquer comme lue" }));
    await waitFor(() => expect(markRead).toHaveBeenCalledWith("t", "1"));
    expect(listNotifications).toHaveBeenCalledWith("t", "u1");
    await waitFor(() => expect(listNotifications).toHaveBeenCalledTimes(2));
  });

  it("affiche vide, et les erreurs de chargement / marquage", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t" });
    (listNotifications as jest.Mock).mockResolvedValueOnce([]);
    const { unmount } = render(<NotificationsPage />);
    expect(await screen.findByText(/Aucune notification/)).toBeInTheDocument();
    unmount();

    (listNotifications as jest.Mock).mockRejectedValueOnce(new Error("Chargement KO"));
    const second = render(<NotificationsPage />);
    expect(await screen.findByText("Chargement KO")).toBeInTheDocument();
    second.unmount();

    (listNotifications as jest.Mock).mockResolvedValue([notif("1", false)]);
    (markRead as jest.Mock).mockRejectedValueOnce(new Error("Marquage KO")).mockRejectedValueOnce("x");
    render(<NotificationsPage />);
    const btn = await screen.findByRole("button", { name: "Marquer comme lue" });
    fireEvent.click(btn);
    expect(await screen.findByText("Marquage KO")).toBeInTheDocument();
    fireEvent.click(btn);
    expect(await screen.findByText("Impossible de marquer comme lue.")).toBeInTheDocument();
  });

  it("s'abonne à un mot-clé et gère l'échec", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t" });
    (listNotifications as jest.Mock).mockResolvedValue([]);
    (subscribe as jest.Mock).mockResolvedValueOnce(undefined).mockRejectedValueOnce(new Error("Abo KO")).mockRejectedValueOnce("x");
    render(<NotificationsPage />);
    const input = screen.getByLabelText(/Mot-clé/);
    const submit = screen.getByRole("button", { name: "S'abonner" });
    fireEvent.change(input, { target: { value: "figurine" } });
    fireEvent.click(submit);
    expect(await screen.findByText(/Abonnement créé pour « figurine »/)).toBeInTheDocument();
    expect(subscribe).toHaveBeenCalledWith("t", "figurine");
    fireEvent.change(input, { target: { value: "k" } });
    fireEvent.click(submit);
    expect(await screen.findByText("Abo KO")).toBeInTheDocument();
    fireEvent.change(input, { target: { value: "k" } });
    fireEvent.click(submit);
    expect(await screen.findByText("Impossible de créer l'abonnement.")).toBeInTheDocument();
  });

  it("choisit un résumé par jour pour un seul sujet", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t" });
    (listNotifications as jest.Mock).mockResolvedValue([]);
    (savePreferences as jest.Mock).mockRejectedValueOnce(new Error("Choix KO")).mockResolvedValueOnce(undefined);
    const { container } = render(<NotificationsPage />);
    const offers: HTMLElement = await screen.findByRole("group", { name: "Offres de prix" });
    await expectNoSeriousViolations(container);
    fireEvent.change(within(offers).getByLabelText(/Par email/), { target: { value: "Daily" } });
    fireEvent.click(within(offers).getByLabelText("Sur le site"));
    const save: HTMLElement = screen.getByRole("button", { name: "Enregistrer mes choix" });
    fireEvent.click(save);
    expect(await screen.findByText("Choix KO")).toBeInTheDocument();
    fireEvent.click(save);
    expect(await screen.findByText("Vos choix sont enregistrés.")).toBeInTheDocument();
    expect(savePreferences).toHaveBeenLastCalledWith("t", { ...preferences, offers: { onSite: false, email: "Daily" } });
  });

  it("une notification mène à la page concernée et devient lue", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t" });
    (listNotifications as jest.Mock).mockResolvedValue([{ ...notif("1", false), link: "/messages" }]);
    render(<NotificationsPage />);
    const link: HTMLElement = await screen.findByRole("link", { name: "msg-1" });
    expect(link).toHaveAttribute("href", "/messages");
    fireEvent.click(link);
    await waitFor(() => expect(markRead).toHaveBeenCalledWith("t", "1"));
  });

  it("retire un centre d'intérêt", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: buyer, loading: false, getToken: async () => "t" });
    (listNotifications as jest.Mock).mockResolvedValue([]);
    (listSubscriptions as jest.Mock).mockResolvedValue([{ id: "s1", keyword: "vinyle" }]);
    (unsubscribe as jest.Mock).mockRejectedValueOnce(new Error("Retrait KO")).mockResolvedValueOnce(undefined);
    render(<NotificationsPage />);
    const button: HTMLElement = await screen.findByRole("button", { name: "Retirer vinyle" });
    fireEvent.click(button);
    expect(await screen.findByText("Retrait KO")).toBeInTheDocument();
    fireEvent.click(button);
    await waitFor(() => expect(button).not.toBeInTheDocument());
    expect(unsubscribe).toHaveBeenCalledWith("t", "s1");
  });
});
