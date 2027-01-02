import { act, fireEvent, render, screen, waitFor, type RenderResult } from "@testing-library/react";
import MyArticlesPage from "../mes-articles/page";
import EditArticlePage from "../mes-articles/[id]/page";
import SellPage from "../vendre/page";
import { useAuth } from "@/lib/auth-context";
import { listCategories, listMyArticles, listParcelSizes, publishArticle, updateArticle, withdrawArticle, type Article } from "@/lib/api/catalog";
import { expectNoSeriousViolations } from "@/test/axe";

const push: jest.Mock = jest.fn();
jest.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/photo", () => ({
  ...jest.requireActual("@/lib/photo"),
  preparePhoto: jest.fn(async (file: File) => `base64:${file.name}`),
}));
jest.mock("@/lib/api/catalog", () => ({
  ...jest.requireActual("@/lib/api/catalog"),
  publishArticle: jest.fn(),
  updateArticle: jest.fn(),
  withdrawArticle: jest.fn(),
  listMyArticles: jest.fn(),
  listCategories: jest.fn(),
  listParcelSizes: jest.fn(),
  getCommissionRate: jest.fn(async () => 0.05),
}));

const article: Article = {
  id: "a1", shopId: "s1", title: "Objet", description: "d", price: 5, shippingCost: 1, categoryId: "c1", status: 1,
  rejectionReason: null, submittedAt: "2026-01-01T00:00:00Z", publishedAt: null, photos: [{ id: "p1" }],
};
const becomeSeller: jest.Mock = jest.fn();

function signIn(roles: string[] | null): void {
  (useAuth as jest.Mock).mockReturnValue({ auth: roles && { userId: "u1", roles }, loading: false, getToken: async () => "t", becomeSeller });
}

function type(label: RegExp, value: string): void {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

function selectPhotos(count: number): void {
  const files: File[] = Array.from({ length: count }, (_, i: number) => new File(["x"], `${i}.jpg`, { type: "image/jpeg" }));
  fireEvent.change(screen.getByLabelText(/Photos/), { target: { files } });
}

function fillIn(): void {
  type(/Titre/, " Titre ");
  type(/Description/, "Une longue description");
  type(/Prix/, "100");
  type(/Taille du colis/, "medium");
  type(/Catégorie/, "c1");
  selectPhotos(1);
}

// Pas de clic : jsdom ignore les fichiers simulés et bloquerait le champ `required`.
const submit = (): boolean => fireEvent.submit(screen.getByRole("button", { name: "Soumettre l'article" }));

beforeEach(() => {
  jest.clearAllMocks();
  signIn(["Buyer", "Seller"]);
  (listCategories as jest.Mock).mockResolvedValue([{ id: "c1", name: "Figurines", createdAt: "2026-01-01T00:00:00Z" }]);
  (listParcelSizes as jest.Mock).mockResolvedValue([
    { code: "medium", name: "Moyen", description: "40 × 30 × 20 cm et 2 kg maximum", shippingCost: 7.9 },
  ]);
  (listMyArticles as jest.Mock).mockResolvedValue([article]);
});

describe("vendre", () => {
  it("publie un article sans parler de boutique, en annonçant le gain", async () => {
    (publishArticle as jest.Mock).mockResolvedValue({});
    const { container }: RenderResult = render(<SellPage />);
    await screen.findByText("Figurines");
    await screen.findByText(/Moyen, 40 × 30 × 20 cm et 2 kg maximum \(7,90/);
    expect(container).not.toHaveTextContent(/boutique/i);
    await expectNoSeriousViolations(container);

    fillIn();
    expect(screen.getByRole("status")).toHaveTextContent(/Vous gagnez 95,00.*moins 5,00.*5 %/);
    submit();

    await waitFor(() => expect(push).toHaveBeenCalledWith("/mes-articles"));
    expect(publishArticle).toHaveBeenCalledWith("t", {
      title: "Titre", description: "Une longue description", price: 100, parcelSize: "medium", categoryId: "c1", photos: ["base64:0.jpg"],
    });
  });

  it("refuse plus de cinq photos sans appeler l'API, et affiche un refus du serveur", async () => {
    (publishArticle as jest.Mock).mockRejectedValue(new Error("Refusé"));
    render(<SellPage />);
    await screen.findByText("Figurines");
    await screen.findByText(/Moyen/);
    selectPhotos(6);
    expect(screen.getByText("5 photos au maximum.")).toBeInTheDocument();
    submit();
    expect(screen.getByText("6 / 5 photos")).toBeInTheDocument();
    expect(screen.getByText("5 photos au maximum.")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent("Corrigez les champs signalés");
    expect(publishArticle).not.toHaveBeenCalled();
    fillIn();
    submit();
    expect(await screen.findByText("Refusé")).toBeInTheDocument();
    expect(push).not.toHaveBeenCalled();
  });

  it("signale sur le moment un champ vide ou trop long, et bloque l'envoi", async () => {
    const { container }: RenderResult = render(<SellPage />);
    await screen.findByText("Figurines");
    expect(screen.queryByText("Indiquez un titre.")).not.toBeInTheDocument();

    fireEvent.blur(screen.getByLabelText(/Titre/));
    expect(screen.getByText("Indiquez un titre.")).toBeInTheDocument();
    type(/Titre/, "a".repeat(201));
    expect(screen.getByText("Titre trop long : 200 caractères au maximum.")).toBeInTheDocument();
    type(/Description/, "b".repeat(4001));
    expect(screen.getByText("Description trop longue : 4000 caractères au maximum.")).toBeInTheDocument();
    expect(screen.getByText("4001 / 4000 caractères")).toBeInTheDocument();
    type(/Description/, "   ");
    expect(screen.getByText("Écrivez une description.")).toBeInTheDocument();
    expect(screen.queryByText("Indiquez un prix, en chiffres.")).not.toBeInTheDocument();

    submit();
    for (const error of ["Indiquez un prix, en chiffres.", "Choisissez une taille de colis.", "Choisissez une catégorie.", "Ajoutez au moins une photo."]) {
      expect(screen.getByText(error)).toBeInTheDocument();
    }
    expect(screen.getByLabelText(/Titre/)).toHaveFocus();
    expect(screen.getByLabelText(/Titre/)).toBeInvalid();
    await expectNoSeriousViolations(container);
    expect(publishArticle).not.toHaveBeenCalled();
  });

  it("explique pourquoi on ne peut pas publier si les tarifs de port ne chargent pas", async () => {
    (listParcelSizes as jest.Mock).mockRejectedValue(new Error("Tarifs indisponibles."));
    render(<SellPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Tarifs indisponibles. Rechargez la page.");
    submit();
    expect(screen.getByText("Tarifs indisponibles. Rechargez la page.")).toBeInTheDocument();
  });

  it("propose à un acheteur de devenir vendeur, et envoie un visiteur se connecter", async () => {
    signIn(["Buyer"]);
    becomeSeller.mockRejectedValueOnce(new Error("Non"));
    const { unmount }: RenderResult = render(<SellPage />);
    fireEvent.click(screen.getByRole("button", { name: "Devenir vendeur" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Non");
    unmount();
    signIn(null);
    render(<SellPage />);
    expect(push).toHaveBeenCalledWith("/login");
  });
});

describe("mes articles", () => {
  it("liste ses articles, avec le gain et le motif d'un refus", async () => {
    (listMyArticles as jest.Mock).mockResolvedValue([article, { ...article, id: "a2", title: "Refusé", status: 2, rejectionReason: "Prix suspect" }]);
    const { container }: RenderResult = render(<MyArticlesPage />);
    expect(await screen.findByRole("link", { name: "Objet" })).toHaveAttribute("href", "/articles/a1");
    expect(await screen.findByText(/Vous gagnez 4,75/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Refusé" })).not.toBeInTheDocument();
    expect(screen.getByText("Prix suspect")).toBeInTheDocument();
    await expectNoSeriousViolations(container);
  });

  it("retire un article après confirmation", async () => {
    (withdrawArticle as jest.Mock).mockRejectedValueOnce(new Error("Déjà acheté")).mockResolvedValueOnce(undefined);
    const { container }: RenderResult = render(<MyArticlesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Retirer Objet" }));
    fireEvent.click(screen.getByRole("button", { name: "Annuler" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Retirer Objet" }));
    await expectNoSeriousViolations(container);
    fireEvent.click(screen.getByRole("button", { name: "Retirer" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Déjà acheté");
    fireEvent.click(screen.getByRole("button", { name: "Retirer" }));
    await waitFor(() => expect(screen.queryByText("Objet")).not.toBeInTheDocument());
    expect(withdrawArticle).toHaveBeenLastCalledWith("t", "a1");
  });

  it("modifie un article en gardant ses photos", async () => {
    (listMyArticles as jest.Mock).mockResolvedValue([{ ...article, description: "Une longue description", shippingCost: 7.9 }]);
    (updateArticle as jest.Mock).mockResolvedValue({});
    const { container }: RenderResult = render(await EditArticlePage({ params: Promise.resolve({ id: "a1" }) } as never));
    expect(await screen.findByLabelText(/Titre/)).toHaveValue("Objet");
    await screen.findByText("Figurines");
    await waitFor(() => expect(screen.getByLabelText(/Taille du colis/)).toHaveValue("medium"));
    await expectNoSeriousViolations(container);
    type(/Prix/, "4");
    fireEvent.click(screen.getByRole("button", { name: "Enregistrer" }));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/mes-articles"));
    expect(updateArticle).toHaveBeenCalledWith("t", "a1", {
      title: "Objet", description: "Une longue description", price: 4, parcelSize: "medium", categoryId: "c1", photos: [],
    });
  });

  it("ne modifie pas l'article d'un autre", async () => {
    render(await EditArticlePage({ params: Promise.resolve({ id: "autre" }) } as never));
    expect(await screen.findByRole("alert")).toHaveTextContent("n'est pas à vous");
  });

  it("dit quand il n'y en a pas, et affiche une erreur", async () => {
    (listMyArticles as jest.Mock).mockResolvedValue([]);
    const { unmount }: RenderResult = render(<MyArticlesPage />);
    expect(await screen.findByText(/pas encore d'article/)).toBeInTheDocument();
    unmount();
    (listMyArticles as jest.Mock).mockRejectedValue(new Error("KO"));
    render(<MyArticlesPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("KO");
  });

  it("se met à jour toute seule pendant le contrôle", async () => {
    jest.useFakeTimers();
    render(<MyArticlesPage />);
    await act(async () => {
      jest.advanceTimersByTime(3100);
    });
    expect((listMyArticles as jest.Mock).mock.calls.length).toBeGreaterThanOrEqual(2);
    jest.useRealTimers();
  });
});
