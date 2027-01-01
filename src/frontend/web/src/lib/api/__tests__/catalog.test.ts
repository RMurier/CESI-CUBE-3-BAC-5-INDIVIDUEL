import { ArticleStatus, articleStatusLabel } from "../catalog";

describe("articleStatusLabel", () => {
  it("affiche un libellé distinct pour chacun des 4 statuts possibles", () => {
    expect(articleStatusLabel(ArticleStatus.PendingReview)).toBe("En cours de contrôle");
    expect(articleStatusLabel(ArticleStatus.Published)).toBe("En ligne");
    expect(articleStatusLabel(ArticleStatus.Rejected)).toBe("Rejeté");
    expect(articleStatusLabel(ArticleStatus.Sold)).toBe("Vendu");
    expect(articleStatusLabel(ArticleStatus.Removed)).toBe("Retiré");
  });
});

import { getArticle, getSeller, listMyArticles, listMyShops, listParcelSizes, listPublishedArticles, listRecommendedArticles, publishArticle, updateArticle, withdrawArticle } from "../catalog";

describe("catalog api", () => {
  const fetchMock = jest.fn();
  beforeEach(() => {
    fetchMock.mockReset();
    global.fetch = fetchMock as unknown as typeof fetch;
  });

  it("liste, article et tailles renvoient le JSON", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => ({ id: "x" }) });
    await expect(listPublishedArticles()).resolves.toEqual({ id: "x" });
    await expect(getArticle("a")).resolves.toEqual({ id: "x" });
    await expect(listParcelSizes()).resolves.toEqual({ id: "x" });
    expect(fetchMock.mock.calls[2][0]).toContain("/parcel-sizes");
  });

  it("listMyShops envoie le jeton du vendeur", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => [] });
    await expect(listMyShops("tok")).resolves.toEqual([]);
    expect(fetchMock.mock.calls[0][0]).toMatch(/\/shops\/mine$/);
    expect(fetchMock.mock.calls[0][1].headers.Authorization).toBe("Bearer tok");
  });

  it("modifie, retire et recommande", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => [] });
    const input = { title: "t", description: "d", price: 1, parcelSize: "small", categoryId: "c1", photos: [] };
    await updateArticle("tok", "a1", input);
    expect(JSON.parse(fetchMock.mock.calls[0][1].body).photos).toBeNull();
    await withdrawArticle("tok", "a1");
    expect(fetchMock.mock.calls[1][1].method).toBe("DELETE");
    await listRecommendedArticles("tok", ["game boy", "vinyle"]);
    expect(new URL(fetchMock.mock.calls[2][0]).search).toBe("?keywords=game+boy&keywords=vinyle");
    fetchMock.mockResolvedValue({ ok: false, json: async () => ({ message: "Déjà acheté" }) });
    await expect(withdrawArticle("tok", "a1")).rejects.toThrow("Déjà acheté");
  });

  it("n'envoie que les filtres remplis", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => [] });
    await listPublishedArticles({ categoryId: "", q: "game boy", minPrice: " ", maxPrice: "80" });
    expect(new URL(fetchMock.mock.calls[0][0]).search).toBe("?q=game+boy&maxPrice=80");
  });

  it("vend sans boutique, liste ses articles et lit le nom du vendeur", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => ({ shopName: "Camille" }) });
    await publishArticle("tok", { title: "t", description: "d", price: 1, parcelSize: "small", categoryId: "c1", photos: [] });
    await listMyArticles("tok");
    await expect(getSeller("a1")).resolves.toEqual({ shopName: "Camille" });
    const urls: string[] = fetchMock.mock.calls.map((call: [string]) => new URL(call[0]).pathname);
    expect(urls).toEqual(["/articles", "/articles/mine", "/articles/a1/seller"]);
    expect(fetchMock.mock.calls[1][1].headers.Authorization).toBe("Bearer tok");
  });

  it("utilise le message d'erreur de l'API, sinon le message par défaut", async () => {
    fetchMock.mockResolvedValueOnce({ ok: false, json: async () => ({ message: "Boom" }) });
    await expect(getArticle("a")).rejects.toThrow("Boom");
    fetchMock.mockResolvedValueOnce({ ok: false, json: async () => Promise.reject(new Error("no body")) });
    await expect(getArticle("a")).rejects.toThrow("Article introuvable.");
  });
});
