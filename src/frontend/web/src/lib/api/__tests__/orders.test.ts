import { createOrder, getOrder, getOrderPayment, getPayoutStatus, listMyOrders, savePayoutAccount } from "../orders";

describe("orders api", () => {
  const fetchMock = jest.fn();
  beforeEach(() => {
    fetchMock.mockReset();
    global.fetch = fetchMock as unknown as typeof fetch;
  });

  it("createOrder poste l'article avec un Bearer et renvoie la commande", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => ({ orderId: "o1" }) });
    await expect(createOrder("tok", "a1")).resolves.toEqual({ orderId: "o1" });
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toContain("/orders");
    expect(init.headers.Authorization).toBe("Bearer tok");
    expect(JSON.parse(init.body)).toEqual({ articleId: "a1" });
  });

  it("remonte le message d'erreur du serveur", async () => {
    fetchMock.mockResolvedValue({ ok: false, json: async () => ({ message: "Cet article n'est plus disponible." }) });
    await expect(createOrder("tok", "a1")).rejects.toThrow("plus disponible");
  });

  it("utilise le message par défaut si le corps n'est pas du JSON", async () => {
    fetchMock.mockResolvedValue({ ok: false, json: async () => { throw new Error("no body"); } });
    await expect(getOrder("tok", "o1")).rejects.toThrow("Commande introuvable.");
    await expect(listMyOrders("tok")).rejects.toThrow("Impossible de charger vos commandes.");
  });

  it("getOrderPayment renvoie null quand l'utilisateur n'est pas l'acheteur", async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 404, json: async () => ({}) });
    await expect(getOrderPayment("tok", "o1")).resolves.toBeNull();
    fetchMock.mockResolvedValue({ ok: true, status: 200, json: async () => ({ publishableKey: "pk", clientSecret: "s", paid: false }) });
    await expect(getOrderPayment("tok", "o1")).resolves.toEqual({ publishableKey: "pk", clientSecret: "s", paid: false });
  });

  it("savePayoutAccount envoie les jetons en PUT", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => ({ state: "Ready", publishableKey: "pk" }) });
    await savePayoutAccount("tok", { bankAccountToken: "btok" });
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toContain("/seller/payout-account");
    expect(init.method).toBe("PUT");
    expect(JSON.parse(init.body)).toEqual({ bankAccountToken: "btok" });
    await expect(getPayoutStatus("tok")).resolves.toEqual({ state: "Ready", publishableKey: "pk" });
  });
});
