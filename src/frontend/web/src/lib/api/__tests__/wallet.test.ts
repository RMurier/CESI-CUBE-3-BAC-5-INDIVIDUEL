import { getWallet, requestPayout } from "../wallet";

describe("wallet api", () => {
  const fetchMock: jest.Mock = jest.fn();
  beforeEach(() => {
    fetchMock.mockReset();
    global.fetch = fetchMock as unknown as typeof fetch;
  });

  it("lit le portefeuille et demande un virement avec le jeton du vendeur", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => ({ amount: 5 }) });
    await getWallet("tok");
    await expect(requestPayout("tok")).resolves.toEqual({ amount: 5 });
    expect(fetchMock.mock.calls[0][0]).toMatch(/\/seller\/wallet$/);
    expect(fetchMock.mock.calls[1][0]).toMatch(/\/seller\/wallet\/payouts$/);
    expect(fetchMock.mock.calls[1][1]).toMatchObject({ method: "POST", headers: { Authorization: "Bearer tok" } });
  });

  it("transmet le message du serveur, sinon un message par défaut", async () => {
    fetchMock.mockResolvedValueOnce({ ok: false, json: async () => ({ message: "Rien à virer" }) });
    await expect(requestPayout("tok")).rejects.toThrow("Rien à virer");
    fetchMock.mockResolvedValueOnce({ ok: false, json: async () => Promise.reject(new Error("vide")) });
    await expect(getWallet("tok")).rejects.toThrow("Impossible de charger votre portefeuille.");
  });
});
