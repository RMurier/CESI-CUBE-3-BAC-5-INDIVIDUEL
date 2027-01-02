import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import AdminPage from "../admin/page";
import { useAuth } from "@/lib/auth-context";
import { isDemoDataEnabled } from "@/lib/demo-data";
import { listCategories } from "@/lib/api/catalog";
import {
  decideArticle,
  deleteMessage,
  listAdminArticles,
  listArticlesToReview,
  listRecentMessages,
  listUsers,
  reactivateUser,
  removeArticle,
  suspendUser,
  type AdminArticle,
  type AdminUser,
} from "@/lib/api/admin";

jest.mock("next/navigation", () => ({ useRouter: () => ({ push: jest.fn() }) }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/demo-data", () => ({ isDemoDataEnabled: jest.fn(), createDemoData: jest.fn() }));
jest.mock("@/lib/api/catalog", () => ({
  ...jest.requireActual("@/lib/api/catalog"),
  listCategories: jest.fn(),
  createCategory: jest.fn(),
}));
jest.mock("@/lib/api/admin", () => ({
  isDataResetEnabled: jest.fn(async () => false),
  resetAllData: jest.fn(),
  listUsers: jest.fn(),
  suspendUser: jest.fn(),
  reactivateUser: jest.fn(),
  listAdminArticles: jest.fn(),
  listArticlesToReview: jest.fn(async () => []),
  decideArticle: jest.fn(),
  loadArticlePhoto: jest.fn(async () => new Blob(["photo"])),
  removeArticle: jest.fn(),
  deleteCategory: jest.fn(),
  listRecentMessages: jest.fn(),
  deleteMessage: jest.fn(),
}));

function signedInWith(roles: string[]) {
  return { auth: { token: "t", userId: "admin-1", roles }, loading: false, getToken: async (): Promise<string> => "t" };
}

const article: AdminArticle = {
  id: "a1",
  shopId: "s1",
  shopName: "Boutique Rétro",
  sellerId: "seller-1",
  title: "Poster dédicacé",
  price: 120,
  status: "Published",
  rejectionReason: null,
  submittedAt: "2026-12-01T10:00:00Z",
  description: "Affiche signée de 1982.",
  reviewReason: null,
  photoIds: ["p1"],
};

const seller: AdminUser = {
  id: "seller-1",
  email: "vendeur@collector.shop",
  displayName: "Vendeur Test",
  roles: ["Buyer", "Seller"],
  isEmailConfirmed: true,
  isSuspended: false,
  suspendedAt: null,
  createdAt: "2026-11-01T10:00:00Z",
};

describe("back-office admin", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    (isDemoDataEnabled as jest.Mock).mockResolvedValue(false);
    jest.spyOn(window, "confirm").mockReturnValue(true);
    (listCategories as jest.Mock).mockResolvedValue([{ id: "c1", name: "Posters", createdAt: "2026-11-01T10:00:00Z" }]);
    (listAdminArticles as jest.Mock).mockResolvedValue([article]);
    (listUsers as jest.Mock).mockResolvedValue([seller]);
    (listRecentMessages as jest.Mock).mockResolvedValue([]);
  });

  it("ne propose les données de démo que là où elles sont activées", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    const { unmount } = render(<AdminPage />);
    await screen.findByText("Posters");
    expect(screen.queryByRole("tab", { name: "Données de démo" })).not.toBeInTheDocument();
    unmount();

    (isDemoDataEnabled as jest.Mock).mockResolvedValue(true);
    render(<AdminPage />);
    fireEvent.click(await screen.findByRole("tab", { name: "Données de démo" }));
    expect(screen.getByRole("button", { name: "Créer les données" })).toBeInTheDocument();
  });

  it("refuse l'accès à un utilisateur sans rôle Admin", () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Buyer"]));
    render(<AdminPage />);
    expect(screen.getByRole("alert")).toHaveTextContent("Accès réservé aux administrateurs");
  });

  it("affiche les catégories par défaut", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Buyer", "Admin"]));
    render(<AdminPage />);
    expect(await screen.findByText("Posters")).toBeInTheDocument();
    expect(listCategories).toHaveBeenCalledTimes(1);
  });

  it("retire un article depuis l'onglet Articles", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    (removeArticle as jest.Mock).mockResolvedValue(undefined);
    render(<AdminPage />);

    fireEvent.click(screen.getByRole("tab", { name: "Articles" }));
    fireEvent.click(await screen.findByRole("button", { name: "Retirer l'article Poster dédicacé" }));

    await waitFor(() => expect(removeArticle).toHaveBeenCalledWith("t", "a1"));
  });

  it("suspend un vendeur depuis l'onglet Utilisateurs", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    (suspendUser as jest.Mock).mockResolvedValue({ ...seller, isSuspended: true });
    render(<AdminPage />);

    fireEvent.click(screen.getByRole("tab", { name: "Utilisateurs" }));
    fireEvent.click(await screen.findByRole("button", { name: "Suspendre Vendeur Test" }));

    await waitFor(() => expect(suspendUser).toHaveBeenCalledWith("t", "seller-1"));
  });

  it("affiche l'erreur renvoyée par l'API", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    (listCategories as jest.Mock).mockRejectedValue(new Error("Impossible de charger les catégories."));
    render(<AdminPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Impossible de charger les catégories.");
  });

  it("n'agit pas si l'admin annule la confirmation", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    (window.confirm as jest.Mock).mockReturnValue(false);
    render(<AdminPage />);

    fireEvent.click(screen.getByRole("tab", { name: "Articles" }));
    fireEvent.click(await screen.findByRole("button", { name: "Retirer l'article Poster dédicacé" }));

    expect(removeArticle).not.toHaveBeenCalled();
  });

  it("laisse l'admin décider d'un article douteux, photo à l'appui", async () => {
    URL.createObjectURL = jest.fn(() => "blob:photo");
    URL.revokeObjectURL = jest.fn();
    const doubtful: AdminArticle = { ...article, id: "a2", title: "Casque", status: "PendingReview", reviewReason: "Prix très élevé." };
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    (listArticlesToReview as jest.Mock).mockResolvedValueOnce([doubtful]).mockResolvedValue([]);
    (decideArticle as jest.Mock).mockResolvedValue(undefined);
    render(<AdminPage />);

    fireEvent.click(screen.getByRole("tab", { name: "Modération" }));
    expect(await screen.findByText("Doute : Prix très élevé.")).toBeInTheDocument();
    expect(await screen.findAllByRole("img", { name: "Photo de l'article" })).toHaveLength(2);
    fireEvent.click(screen.getByRole("button", { name: "Refuser Casque" }));

    await waitFor(() => expect(decideArticle).toHaveBeenCalledWith("t", "a2", "reject"));
    expect(await screen.findByText("Rien à vérifier : le contrôle automatique a tout traité.")).toBeInTheDocument();
    expect(screen.getByText("Poster dédicacé")).toBeInTheDocument();
  });

  it("supprime un message depuis l'onglet Modération", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    (listRecentMessages as jest.Mock).mockResolvedValue([
      { id: "m1", conversationId: "a1:b1", senderId: "u2", content: "Message insultant", sentAt: "2026-12-01T10:00:00Z", deletedAt: null },
    ]);
    (deleteMessage as jest.Mock).mockResolvedValue(undefined);
    render(<AdminPage />);

    fireEvent.click(screen.getByRole("tab", { name: "Modération" }));
    fireEvent.click(await screen.findByRole("button", { name: "Supprimer ce message" }));

    await waitFor(() => expect(deleteMessage).toHaveBeenCalledWith("t", "m1"));
  });

  it("réactive un compte suspendu", async () => {
    (useAuth as jest.Mock).mockReturnValue(signedInWith(["Admin"]));
    (listUsers as jest.Mock).mockResolvedValue([{ ...seller, isSuspended: true }]);
    (reactivateUser as jest.Mock).mockResolvedValue(seller);
    render(<AdminPage />);

    fireEvent.click(screen.getByRole("tab", { name: "Utilisateurs" }));
    fireEvent.click(await screen.findByRole("button", { name: "Réactiver Vendeur Test" }));

    await waitFor(() => expect(reactivateUser).toHaveBeenCalledWith("t", "seller-1"));
  });
});
