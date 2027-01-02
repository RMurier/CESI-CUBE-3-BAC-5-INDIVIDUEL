import { fireEvent, render, screen, type RenderResult } from "@testing-library/react";
import CataloguePage from "../page";
import { ArticleDetailClient } from "../articles/[id]/ArticleDetailClient";
import LoginPage from "../login/page";
import RegisterPage from "../register/page";
import AccountPage from "../compte/page";
import PrivacyPage from "../confidentialite/page";
import OrdersPage from "../commandes/page";
import AdminPage from "../admin/page";
import { useAuth } from "@/lib/auth-context";
import { getArticle, listCategories, listPublishedArticles, type Article, type Category } from "@/lib/api/catalog";
import { getPayoutStatus, listMyOrders, type Order } from "@/lib/api/orders";
import {
  listAdminArticles,
  listArticlesToReview,
  listRecentMessages,
  listUsers,
  type AdminArticle,
  type AdminChatMessage,
  type AdminUser,
} from "@/lib/api/admin";
import WalletPage from "../portefeuille/page";
import { expectNoSeriousViolations } from "@/test/axe";

jest.mock("next/navigation", () => ({ useRouter: () => ({ push: jest.fn() }) }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/catalog", () => ({
  ...jest.requireActual("@/lib/api/catalog"),
  listPublishedArticles: jest.fn(),
  listCategories: jest.fn(),
  getArticle: jest.fn(),
  getCommissionRate: jest.fn(async () => 0.05),
  getSeller: jest.fn(async () => ({ sellerId: "v1", shopName: "Camille", reputation: { average: null, count: 0 } })),
  listMyShops: jest.fn(async () => []),
  createCategory: jest.fn(),
}));
jest.mock("@/lib/api/orders", () => ({
  ...jest.requireActual("@/lib/api/orders"),
  listMyOrders: jest.fn(),
  listMySales: jest.fn().mockResolvedValue([]),
  getPayoutStatus: jest.fn(),
  savePayoutAccount: jest.fn(),
  createOrder: jest.fn(),
}));
jest.mock("@/lib/api/wallet", () => ({
  getWallet: async (): Promise<object> => ({ available: 10, pending: 0, awaitingReception: 0, totalEarned: 10, sales: [], payouts: [] }),
  requestPayout: jest.fn(),
}));
jest.mock("@/lib/api/admin", () => ({
  isDataResetEnabled: jest.fn(async () => false),
  resetAllData: jest.fn(),
  listUsers: jest.fn(),
  suspendUser: jest.fn(),
  reactivateUser: jest.fn(),
  listAdminArticles: jest.fn(),
  listArticlesToReview: jest.fn(),
  decideArticle: jest.fn(),
  loadArticlePhoto: jest.fn(async () => new Blob([])),
  removeArticle: jest.fn(),
  deleteCategory: jest.fn(),
  listRecentMessages: jest.fn(),
  deleteMessage: jest.fn(),
}));

interface MockAuth {
  auth: { token: string; userId: string; email: string; displayName: string; roles: string[] } | null;
  loading: boolean;
  getToken: () => Promise<string>;
  login: jest.Mock;
  register: jest.Mock;
  becomeSeller: jest.Mock;
}

function authAs(roles: string[] | null): MockAuth {
  return {
    auth: roles === null ? null : { token: "t", userId: "u1", email: "a@b.c", displayName: "Alice", roles },
    loading: false,
    getToken: async (): Promise<string> => "t",
    login: jest.fn(),
    register: jest.fn(),
    becomeSeller: jest.fn(),
  };
}

const article: Article = {
  id: "a1",
  shopId: "s1",
  title: "Figurine rare",
  description: "Très belle pièce",
  price: 10,
  shippingCost: 2,
  categoryId: null,
  status: 1,
  rejectionReason: null,
  submittedAt: "2026-01-01T10:00:00Z",
  publishedAt: "2026-01-02T10:00:00Z",
  photos: [{ id: "p1" }, { id: "p2" }],
};

const category: Category = { id: "c1", name: "Posters", createdAt: "2026-11-01T10:00:00Z" };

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
  sellerId: "seller-1",
  sellerAmount: 94.5,
  shippedAt: null,
  receivedAt: null, trackingNumber: null,
};

const adminArticle: AdminArticle = {
  id: "a1",
  shopId: "s1",
  shopName: "Boutique Rétro",
  sellerId: "seller-1",
  title: "Poster dédicacé",
  price: 120,
  status: "Published",
  rejectionReason: null,
  submittedAt: "2026-12-01T10:00:00Z",
  description: "Affiche signée.",
  reviewReason: null,
  photoIds: ["p1"],
};

const adminUser: AdminUser = {
  id: "seller-1",
  email: "vendeur@collector.shop",
  displayName: "Vendeur Test",
  roles: ["Buyer", "Seller"],
  isEmailConfirmed: true,
  isSuspended: false,
  suspendedAt: null,
  createdAt: "2026-11-01T10:00:00Z",
};

const chatMessage: AdminChatMessage = {
  id: "m1",
  conversationId: "a1:b1",
  senderId: "u2",
  content: "Bonjour",
  sentAt: "2026-12-01T10:00:00Z",
  deletedAt: null,
};

beforeEach(() => {
  jest.clearAllMocks();
  localStorage.clear();
  (useAuth as jest.Mock).mockReturnValue({ auth: null, loading: false, getToken: async () => "t" });
  (listCategories as jest.Mock).mockResolvedValue([category]);
  (listPublishedArticles as jest.Mock).mockResolvedValue([article]);
  (getArticle as jest.Mock).mockResolvedValue(article);
  (listMyOrders as jest.Mock).mockResolvedValue([order]);
  (getPayoutStatus as jest.Mock).mockResolvedValue({ state: "None", publishableKey: "pk_test" });
  jest.mocked(listArticlesToReview).mockResolvedValue([{ ...adminArticle, id: "douteux", status: "PendingReview", reviewReason: "Prix très élevé." }]);
  (listAdminArticles as jest.Mock).mockResolvedValue([adminArticle]);
  (listUsers as jest.Mock).mockResolvedValue([adminUser]);
  (listRecentMessages as jest.Mock).mockResolvedValue([chatMessage]);
});

describe("accessibilité (axe-core, impacts serious et critical)", () => {
  it("catalogue (/)", async () => {
    const { container }: RenderResult = render(<CataloguePage />);
    await screen.findByText("Figurine rare");
    await screen.findByRole("button", { name: "Posters" });
    await expectNoSeriousViolations(container);
  });

  it("détail article (/articles/[id])", async () => {
    (useAuth as jest.Mock).mockReturnValue(authAs(["Buyer"]));
    const { container }: RenderResult = render(<ArticleDetailClient id="a1" />);
    await screen.findByRole("button", { name: "Acheter" });
    await expectNoSeriousViolations(container);
  });

  it("connexion (/login)", async () => {
    (useAuth as jest.Mock).mockReturnValue(authAs(null));
    const { container }: RenderResult = render(<LoginPage />);
    await expectNoSeriousViolations(container);
  });

  it("inscription (/register)", async () => {
    (useAuth as jest.Mock).mockReturnValue(authAs(null));
    const { container }: RenderResult = render(<RegisterPage />);
    await expectNoSeriousViolations(container);
  });

  it("compte (/compte)", async () => {
    (useAuth as jest.Mock).mockReturnValue(authAs(["Buyer", "Seller"]));
    const { container }: RenderResult = render(<AccountPage />);
    expect(screen.getByRole("link", { name: "Mes articles" })).toBeInTheDocument();
    await expectNoSeriousViolations(container);
  });

  it("confidentialité (/confidentialite)", async () => {
    const { container }: RenderResult = render(<PrivacyPage />);
    await expectNoSeriousViolations(container);
  });

  it("portefeuille (/portefeuille), formulaire du RIB compris", async () => {
    (useAuth as jest.Mock).mockReturnValue(authAs(["Buyer", "Seller"]));
    const { container }: RenderResult = render(<WalletPage />);
    await screen.findByRole("button", { name: "Enregistrer" });
    await screen.findByRole("button", { name: "Virer vers mon RIB" });
    await expectNoSeriousViolations(container);
  });

  it("commandes (/commandes)", async () => {
    (useAuth as jest.Mock).mockReturnValue(authAs(["Buyer"]));
    const { container }: RenderResult = render(<OrdersPage />);
    await screen.findByText("Poster dédicacé");
    await expectNoSeriousViolations(container);
  });

  it("back-office (/admin), chaque onglet", async () => {
    (useAuth as jest.Mock).mockReturnValue(authAs(["Admin"]));
    const { container }: RenderResult = render(<AdminPage />);

    await screen.findByText("Posters");
    await expectNoSeriousViolations(container);

    fireEvent.click(screen.getByRole("tab", { name: "Articles" }));
    await screen.findByText("Poster dédicacé");
    await expectNoSeriousViolations(container);

    fireEvent.click(screen.getByRole("tab", { name: "Utilisateurs" }));
    await screen.findByText("Vendeur Test");
    await expectNoSeriousViolations(container);

    URL.createObjectURL = jest.fn(() => "blob:photo");
    URL.revokeObjectURL = jest.fn();
    fireEvent.click(screen.getByRole("tab", { name: "Modération" }));
    await screen.findAllByRole("img", { name: "Photo de l'article" });
    await screen.findByText("Bonjour");
    await expectNoSeriousViolations(container);
  });
});

describe("gate axe-core", () => {
  it("échoue sur une image sans texte alternatif en nommant la règle", async () => {
    // eslint-disable-next-line @next/next/no-img-element, jsx-a11y/alt-text -- violation volontaire
    const { container }: RenderResult = render(<img src="/x.png" />);
    await expect(expectNoSeriousViolations(container)).rejects.toThrow("image-alt");
  });
});
