import { existsSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { listAdminArticles, type AdminArticle } from "../api/admin";
import { createCategory, listCategories, publishArticle } from "../api/catalog";
import { getPreferences, listSubscriptions, savePreferences, subscribe } from "../api/notification";
import { getPayoutStatus, savePayoutAccount } from "../api/orders";
import { createDemoData, type DemoArticle, type DemoCatalogue, type DemoSeller } from "../demo-data";
import { createBankAccountToken, createIdentityToken } from "../stripe";

jest.mock("../api/admin", () => ({ listAdminArticles: jest.fn() }));
jest.mock("../api/catalog", () => ({ listCategories: jest.fn(), createCategory: jest.fn(), publishArticle: jest.fn() }));
jest.mock("../api/orders", () => ({ getPayoutStatus: jest.fn(), savePayoutAccount: jest.fn() }));
jest.mock("../api/notification", () => ({
  listSubscriptions: jest.fn(),
  getPreferences: jest.fn(),
  savePreferences: jest.fn(),
  subscribe: jest.fn(),
}));
jest.mock("../stripe", () => ({ createIdentityToken: jest.fn(), createBankAccountToken: jest.fn() }));
jest.mock("../photo", () => ({ preparePhoto: async (): Promise<string> => "cGhvdG8=" }));
jest.mock("../jwt", () => ({ decodeJwt: (token: string): { sub: string } => ({ sub: token }) }));

const demoFolder: string = join(process.cwd(), "public", "demo");
const catalogue: DemoCatalogue = JSON.parse(readFileSync(join(demoFolder, "catalogue.json"), "utf-8"));
const articles: DemoArticle[] = catalogue.sellers.flatMap((s: DemoSeller) => s.articles);

const originalFetch: typeof fetch = global.fetch;
let loginStatus: number;
let registered: string[];

function run(onProgress: (message: string) => void = () => undefined): Promise<number> {
  return createDemoData({ adminToken: "admin", adminEmail: "moi@exemple.fr", password: "motdepasse", onProgress });
}

function reply(status: number, body: unknown = {}): Response {
  return { ok: status < 400, status, json: async () => body, blob: async () => new Blob(["x"]) } as Response;
}

describe("createDemoData", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    loginStatus = 200;
    registered = [];
    global.fetch = jest.fn(async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
      const url: string = String(input);
      const body: Record<string, string> = init?.body ? JSON.parse(String(init.body)) : {};
      if (url === "/demo/catalogue.json") return reply(200, catalogue);
      if (url.endsWith("/auth/register")) registered.push(body.email);
      if (url.endsWith("/auth/login")) return reply(loginStatus, { accessToken: "buyer", refreshToken: body.email });
      if (url.endsWith("/auth/refresh")) return reply(200, { accessToken: body.refreshToken });
      return reply(200);
    });
    (listAdminArticles as jest.Mock).mockResolvedValue([]);
    (listSubscriptions as jest.Mock).mockResolvedValue([]);
    (getPreferences as jest.Mock).mockResolvedValue({ interests: { onSite: true, email: "Immediate" }, offers: { onSite: true, email: "Immediate" } });
    (listCategories as jest.Mock)
      .mockReset()
      .mockResolvedValueOnce([])
      .mockResolvedValue(catalogue.categories.map((name: string) => ({ id: `id-${name}`, name })));
    (createIdentityToken as jest.Mock).mockResolvedValue("ct");
    (createBankAccountToken as jest.Mock).mockResolvedValue("btok");
    (getPayoutStatus as jest.Mock).mockResolvedValue({ state: "None", publishableKey: "pk_test_x" });
    (savePayoutAccount as jest.Mock).mockResolvedValue({ state: "Ready", publishableKey: "pk_test_x" });
  });

  afterAll(() => {
    global.fetch = originalFetch;
  });

  it("remplit un site vide", async () => {
    expect(await run()).toBe(0);
    expect(createCategory).toHaveBeenCalledTimes(catalogue.categories.length);
    expect(registered).toEqual(["moi+acheteur@exemple.fr", "moi+vendeur1@exemple.fr", "moi+vendeur2@exemple.fr", "moi+vendeur3@exemple.fr"]);
    // Un email par article serait pénible : résumé quotidien avant de s'abonner.
    expect(savePreferences).toHaveBeenCalledWith("buyer", { interests: { onSite: true, email: "Daily" }, offers: { onSite: true, email: "Immediate" } });
    expect(subscribe).toHaveBeenCalledTimes(2);
    expect(publishArticle).toHaveBeenCalledTimes(articles.length);
    expect(publishArticle).toHaveBeenCalledWith(
      "moi+vendeur1@exemple.fr",
      expect.objectContaining({ title: articles[0].title, categoryId: `id-${articles[0].category}`, photos: articles[0].photos.map(() => "cGhvdG8=") }),
    );
  });

  it("garde ce qui existe et ne recrée que l'article retiré", async () => {
    const existing: Partial<AdminArticle>[] = catalogue.sellers.flatMap((seller: DemoSeller, index: number) =>
      seller.articles.map((article: DemoArticle) => ({
        title: article.title,
        sellerId: `moi+vendeur${index + 1}@exemple.fr`,
        status: "Published" as const,
      })),
    );
    existing[0].status = "Removed";
    (listSubscriptions as jest.Mock).mockResolvedValue([{ id: "s", keyword: "vinyle" }]);
    (listAdminArticles as jest.Mock).mockResolvedValue(existing);
    await run();

    expect(savePreferences).not.toHaveBeenCalled();
    expect((subscribe as jest.Mock).mock.calls).toEqual([["buyer", "Game Boy"]]);
    expect(publishArticle).toHaveBeenCalledTimes(1);
    expect((publishArticle as jest.Mock).mock.calls[0][1].title).toBe(existing[0].title);
  });

  it("n'envoie rien à Stripe et ne publie rien avec une clé réelle", async () => {
    (getPayoutStatus as jest.Mock).mockResolvedValue({ state: "None", publishableKey: "pk_live_x" });
    await expect(run()).rejects.toThrow("Clé Stripe réelle");
    expect(createIdentityToken).not.toHaveBeenCalled();
    expect(publishArticle).not.toHaveBeenCalled();
  });

  it("crée quand même les articles si les paiements sont indisponibles, et le signale", async () => {
    (getPayoutStatus as jest.Mock).mockRejectedValue(new Error("Le paiement n'est pas disponible"));
    expect(await run()).toBe(catalogue.sellers.length);
    expect(publishArticle).toHaveBeenCalledTimes(articles.length);
  });

  it("attend puis reprend quand le site limite les connexions", async () => {
    jest.spyOn(global, "setTimeout").mockImplementation(((callback: () => void) => {
      callback();
      return 0;
    }) as unknown as typeof setTimeout);
    (global.fetch as jest.Mock).mockResolvedValueOnce(reply(200, catalogue)).mockResolvedValueOnce(reply(429));
    const messages: string[] = [];
    expect(await run((message: string) => messages.push(message))).toBe(0);
    expect(messages.filter((message: string) => message.includes("pause"))).toHaveLength(1);
    jest.restoreAllMocks();
  });

  it("refuse une deuxième création en parallèle", async () => {
    const first: Promise<number> = run();
    await expect(run()).rejects.toThrow("déjà en cours");
    expect(await first).toBe(0);
  });

  it("reconnaît une catégorie existante écrite autrement", async () => {
    (listCategories as jest.Mock).mockReset().mockResolvedValue(catalogue.categories.map((name: string) => ({ id: name, name: name.toUpperCase() })));
    await run();
    expect(createCategory).not.toHaveBeenCalled();
    expect((publishArticle as jest.Mock).mock.calls[0][1].categoryId).toBe(articles[0].category);
  });

  it("explique qu'il faut reprendre le même mot de passe", async () => {
    loginStatus = 401;
    await expect(run()).rejects.toThrow("autre mot de passe");
  });
});

describe("catalogue de démonstration", () => {
  it.each(articles.map((article: DemoArticle): [string, DemoArticle] => [article.title, article]))("%s serait accepté par le site", (_title: string, article: DemoArticle) => {
    expect(["small", "medium", "large", "extra-large"]).toContain(article.parcelSize);
    expect(catalogue.categories).toContain(article.category);
    expect(article.description.length).toBeGreaterThanOrEqual(10);
    expect(article.price).toBeGreaterThan(0);
    expect(article.photos.length).toBeGreaterThan(0);
    expect(article.photos.length).toBeLessThanOrEqual(5);
    const credits: string = readFileSync(join(demoFolder, "CREDITS.md"), "utf-8");
    for (const photo of article.photos) {
      expect(existsSync(join(demoFolder, "photos", photo))).toBe(true);
      expect(credits).toContain(photo);
    }
  });
});
