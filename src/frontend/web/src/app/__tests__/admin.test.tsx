import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import AdminPage from "../admin/page";
import { useAuth } from "@/lib/auth-context";
import { listCategories } from "@/lib/api/catalog";
import {
  listAdminArticles,
  listRecentMessages,
  listUsers,
  removeArticle,
  suspendUser,
  type AdminArticle,
  type AdminUser,
} from "@/lib/api/admin";

jest.mock("next/navigation", () => ({ useRouter: () => ({ push: jest.fn() }) }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/catalog", () => ({
  ...jest.requireActual("@/lib/api/catalog"),
  listCategories: jest.fn(),
  createCategory: jest.fn(),
}));
jest.mock("@/lib/api/admin", () => ({
  listUsers: jest.fn(),
  suspendUser: jest.fn(),
  reactivateUser: jest.fn(),
  listAdminArticles: jest.fn(),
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
    (listCategories as jest.Mock).mockResolvedValue([{ id: "c1", name: "Posters", createdAt: "2026-11-01T10:00:00Z" }]);
    (listAdminArticles as jest.Mock).mockResolvedValue([article]);
    (listUsers as jest.Mock).mockResolvedValue([seller]);
    (listRecentMessages as jest.Mock).mockResolvedValue([]);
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
});
