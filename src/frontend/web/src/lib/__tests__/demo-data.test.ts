import { existsSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { listAdminArticles, type AdminArticle } from "../api/admin";
import { createArticle, createCategory, createShop, listCategories, listMyShops } from "../api/catalog";
import { getPayoutStatus, savePayoutAccount } from "../api/orders";
import { createDemoData, type DemoArticle, type DemoCatalogue, type DemoSeller, type DemoShop } from "../demo-data";
import { createBankAccountToken, createIdentityToken } from "../stripe";

jest.mock("../api/admin", () => ({ listAdminArticles: jest.fn() }));
jest.mock("../api/catalog", () => ({ listMyShops: jest.fn(), listCategories: jest.fn(), createCategory: jest.fn(), createShop: jest.fn(), createArticle: jest.fn() }));
jest.mock("../api/orders", () => ({ getPayoutStatus: jest.fn(), savePayoutAccount: jest.fn() }));
jest.mock("../stripe", () => ({ createIdentityToken: jest.fn(), createBankAccountToken: jest.fn() }));
jest.mock("../photo", () => ({ preparePhoto: async (): Promise<string> => "cGhvdG8=" }));
jest.mock("../jwt", () => ({ decodeJwt: (token: string): { sub: string } => ({ sub: token }) }));

const demoFolder: string = join(process.cwd(), "public", "demo");
const catalogue: DemoCatalogue = JSON.parse(readFileSync(join(demoFolder, "catalogue.json"), "utf-8"));
const articles: DemoArticle[] = catalogue.sellers.flatMap((s: DemoSeller) => s.shops.flatMap((shop: DemoShop) => shop.articles));
const shopCount: number = catalogue.sellers.flatMap((s: DemoSeller) => s.shops).length;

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
    (listMyShops as jest.Mock).mockResolvedValue([]);
    (listCategories as jest.Mock)
      .mockReset()
      .mockResolvedValueOnce([])
      .mockResolvedValue(catalogue.categories.map((name: string) => ({ id: `id-${name}`, name })));
    (createShop as jest.Mock).mockImplementation(async (_token: string, name: string) => ({ id: `shop-${name}` }));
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
    expect(createShop).toHaveBeenCalledTimes(shopCount);
    expect(createArticle).toHaveBeenCalledTimes(articles.length);
    expect(createArticle).toHaveBeenCalledWith(
      "moi+vendeur1@exemple.fr",
      `shop-${catalogue.sellers[0].shops[0].name}`,
      expect.objectContaining({ title: articles[0].title, categoryId: `id-${articles[0].category}`, photos: articles[0].photos.map(() => "cGhvdG8=") }),
    );
  });

  it("garde ce qui existe et ne recrée que l'article retiré", async () => {
    const existing: Partial<AdminArticle>[] = catalogue.sellers.flatMap((seller: DemoSeller, index: number) =>
      seller.shops.flatMap((shop: DemoShop) =>
        shop.articles.map((article: DemoArticle) => ({
          title: article.title,
          shopName: shop.name,
          shopId: `existing-${shop.name}`,
          sellerId: `moi+vendeur${index + 1}@exemple.fr`,
          status: "Published" as const,
        })),
      ),
    );
    existing[0].status = "Removed";
    (listAdminArticles as jest.Mock).mockResolvedValue(existing);
    (listMyShops as jest.Mock).mockImplementation(async (token: string) =>
      catalogue.sellers[Number(token.match(/vendeur(\d)/)?.[1]) - 1].shops.map((shop: DemoShop) => ({ id: `existing-${shop.name}`, name: shop.name })),
    );

    await run();

    expect(createShop).not.toHaveBeenCalled();
    expect(createArticle).toHaveBeenCalledTimes(1);
    expect((createArticle as jest.Mock).mock.calls[0][1]).toBe(existing[0].shopId);
  });

  it("reprend une boutique restée vide après une coupure", async () => {
    const name: string = catalogue.sellers[0].shops[0].name;
    (listMyShops as jest.Mock).mockResolvedValueOnce([{ id: "vide", name, articleCount: 0 }]);
    await run();
    expect(createShop).toHaveBeenCalledTimes(shopCount - 1);
    expect((createArticle as jest.Mock).mock.calls[0][1]).toBe("vide");
  });

  it("n'envoie rien à Stripe et ne publie rien avec une clé réelle", async () => {
    (getPayoutStatus as jest.Mock).mockResolvedValue({ state: "None", publishableKey: "pk_live_x" });
    await expect(run()).rejects.toThrow("Clé Stripe réelle");
    expect(createIdentityToken).not.toHaveBeenCalled();
    expect(createShop).not.toHaveBeenCalled();
  });

  it("crée quand même les articles si les paiements sont indisponibles, et le signale", async () => {
    (getPayoutStatus as jest.Mock).mockRejectedValue(new Error("Le paiement n'est pas disponible"));
    expect(await run()).toBe(catalogue.sellers.length);
    expect(createArticle).toHaveBeenCalledTimes(articles.length);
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
    expect((createArticle as jest.Mock).mock.calls[0][2].categoryId).toBe(articles[0].category);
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
