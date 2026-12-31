import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { ShopDetailClient } from "../boutiques/[shopId]/ShopDetailClient";
import { useAuth } from "@/lib/auth-context";
import { createArticle, getShop, listCategories, listParcelSizes, type Category, type ParcelSize } from "@/lib/api/catalog";

jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/photo", () => ({
  ...jest.requireActual("@/lib/photo"),
  preparePhoto: jest.fn(async (file: File) => `base64:${file.name}`),
}));
jest.mock("@/lib/api/catalog", () => ({
  ...jest.requireActual("@/lib/api/catalog"),
  getShop: jest.fn(),
  createArticle: jest.fn(),
  listCategories: jest.fn(),
  listParcelSizes: jest.fn(),
  getCommissionRate: jest.fn(async () => 0.05),
}));

const shop = {
  id: "s1",
  sellerId: "u1",
  name: "Ma boutique",
  description: "Une description",
  createdAt: "2026-01-01T00:00:00Z",
  articles: [
    { id: "a1", shopId: "s1", title: "Objet", description: "d", price: 5, shippingCost: 1, categoryId: "c1", status: 0, rejectionReason: null, submittedAt: "x", publishedAt: null, photos: [] },
  ],
};

const categories: Category[] = [{ id: "c1", name: "Figurines", createdAt: "2026-01-01T00:00:00Z" }];

const parcelSizes: ParcelSize[] = [{ code: "medium", name: "Moyen", description: "40 × 30 × 20 cm et 2 kg maximum", shippingCost: 7.9 }];

function type(label: RegExp, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

function selectPhotos(count: number): void {
  const files: File[] = Array.from({ length: count }, (_, i) => new File(["x"], `${i}.jpg`, { type: "image/jpeg" }));
  fireEvent.change(screen.getByLabelText(/Photos/), { target: { files } });
}

describe("ShopDetailClient", () => {
  beforeEach(() => {
    (listCategories as jest.Mock).mockResolvedValue(categories);
    (listParcelSizes as jest.Mock).mockResolvedValue(parcelSizes);
  });

  it("affiche la boutique et ses articles sans formulaire pour un visiteur", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null });
    (getShop as jest.Mock).mockResolvedValue(shop);
    render(<ShopDetailClient shopId="s1" />);
    expect(screen.getByText(/Chargement de la boutique/)).toBeInTheDocument();
    expect(await screen.findByText("Ma boutique")).toBeInTheDocument();
    expect(screen.getByText("Objet")).toBeInTheDocument();
    expect(screen.queryByText("Publier un article")).not.toBeInTheDocument();
  });

  it("montre au vendeur ce qu'il gagnera, pendant la saisie et sur ses articles", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: { token: "t", userId: "u1" }, getToken: async () => "t" });
    (getShop as jest.Mock).mockResolvedValue(shop);
    render(<ShopDetailClient shopId="s1" />);
    expect(await screen.findByText(/Vous gagnez 4,70/)).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent(/Indiquez le prix/);
    await screen.findByText(/Moyen, 40/);
    type(/Prix/, "100");
    fireEvent.change(screen.getByLabelText(/Taille du colis/), { target: { value: "medium" } });
    expect(screen.getByRole("status")).toHaveTextContent(/Vous gagnez 94,60.*moins 5,40.*5 %/);
  });

  it("affiche un message si aucun article", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null });
    (getShop as jest.Mock).mockResolvedValue({ ...shop, description: null, articles: [] });
    render(<ShopDetailClient shopId="s1" />);
    expect(await screen.findByText(/Aucun article pour/)).toBeInTheDocument();
  });

  it("affiche l'erreur", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null });
    (getShop as jest.Mock).mockRejectedValue(new Error("Introuvable"));
    render(<ShopDetailClient shopId="s1" />);
    expect(await screen.findByText("Introuvable")).toBeInTheDocument();
  });

  it("rafraîchit périodiquement", async () => {
    jest.useFakeTimers();
    (useAuth as jest.Mock).mockReturnValue({ auth: null });
    (getShop as jest.Mock).mockResolvedValue(shop);
    render(<ShopDetailClient shopId="s1" />);
    await act(async () => {
      jest.advanceTimersByTime(3100);
    });
    expect((getShop as jest.Mock).mock.calls.length).toBeGreaterThanOrEqual(2);
    jest.useRealTimers();
  });

  it("explique pourquoi on ne peut pas publier si les tarifs de port ne chargent pas", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: { token: "t", userId: "u1" }, getToken: async () => "t" });
    (getShop as jest.Mock).mockResolvedValue(shop);
    (listParcelSizes as jest.Mock).mockRejectedValue(new Error("Impossible de charger les tailles de colis."));
    render(<ShopDetailClient shopId="s1" />);
    expect(await screen.findByText(/Impossible de charger les tailles de colis/)).toBeInTheDocument();
  });

  it("refuse plus de cinq photos sans appeler l'API", async () => {
    (createArticle as jest.Mock).mockClear();
    (useAuth as jest.Mock).mockReturnValue({ auth: { token: "t", userId: "u1" }, getToken: async () => "t" });
    (getShop as jest.Mock).mockResolvedValue(shop);
    render(<ShopDetailClient shopId="s1" />);
    await screen.findByText("Publier un article");
    selectPhotos(6);
    fireEvent.submit(screen.getByRole("button", { name: "Soumettre l'article" }));
    expect(await screen.findByText("5 photos au maximum.")).toBeInTheDocument();
    expect(createArticle).not.toHaveBeenCalled();
  });

  it("le propriétaire soumet un article, puis voit les erreurs", async () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: { token: "t", userId: "u1" }, getToken: async () => "t" });
    (getShop as jest.Mock).mockResolvedValue(shop);
    (createArticle as jest.Mock).mockResolvedValueOnce({}).mockRejectedValueOnce(new Error("Refusé")).mockRejectedValueOnce("x");
    render(<ShopDetailClient shopId="s1" />);
    await screen.findByText("Publier un article");
    await screen.findByText("Figurines"); // attend le chargement des catégories dans le <select>
    await screen.findByText(/Moyen, 40 × 30 × 20 cm et 2 kg maximum \(7,90/);
    expect(screen.queryByLabelText(/Frais de port/)).not.toBeInTheDocument();
    const fillAll = () => {
      type(/Titre/, "Titre");
      type(/Description/, "Une longue description");
      type(/Prix/, "12.5");
      fireEvent.change(screen.getByLabelText(/Taille du colis/), { target: { value: "medium" } });
      fireEvent.change(screen.getByLabelText(/Catégorie/), { target: { value: "c1" } });
      selectPhotos(1);
    };
    // Pas de clic : jsdom ignore les fichiers simulés et bloquerait le champ `required`.
    const submit = (): boolean => fireEvent.submit(screen.getByRole("button", { name: "Soumettre l'article" }));

    fillAll();
    submit();
    await waitFor(() =>
      expect(createArticle).toHaveBeenCalledWith("t", "s1", {
        title: "Titre",
        description: "Une longue description",
        price: 12.5,
        parcelSize: "medium",
        categoryId: "c1",
        photos: ["base64:0.jpg"],
      }),
    );
    fillAll();
    submit();
    expect(await screen.findByText("Refusé")).toBeInTheDocument();
    fillAll();
    submit();
    expect(await screen.findByText("Impossible de soumettre l'article.")).toBeInTheDocument();
  });
});
