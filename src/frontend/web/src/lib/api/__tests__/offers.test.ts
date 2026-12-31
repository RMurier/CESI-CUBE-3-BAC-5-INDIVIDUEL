import { isDataResetEnabled, resetAllData } from "../admin";
import { getSellerProfile } from "../catalog";
import { answerOffer, getLatestOffer, makeOffer } from "../offers";

const fetchMock: jest.Mock = jest.fn();
beforeEach(() => {
  fetchMock.mockReset();
  global.fetch = fetchMock as unknown as typeof fetch;
});

it("appelle les bonnes adresses", async () => {
  fetchMock.mockResolvedValue({ ok: true, json: async () => ({ offer: null, resetEnabled: true }) });
  await expect(getLatestOffer("t", "a1", "b1")).resolves.toBeNull();
  await makeOffer("t", "a1", "b1", 70);
  await answerOffer("t", "o1", "refuse");
  await getSellerProfile("v1");
  await resetAllData("t", "SUPPRIMER");
  await expect(isDataResetEnabled()).resolves.toBe(true);
  const calls: [string, RequestInit][] = fetchMock.mock.calls;
  expect(calls.map(([url]: [string, RequestInit]) => url.replace(/^https?:\/\/[^/]+/, ""))).toEqual([
    "/articles/a1/offer?buyerId=b1", "/articles/a1/offers", "/offers/o1/refuse", "/sellers/v1", "/admin/reset", "/api/demo",
  ]);
  expect(calls[1][1].body).toBe(JSON.stringify({ amount: 70, buyerId: "b1" }));
});

it("transmet la raison d'un refus", async () => {
  fetchMock.mockResolvedValueOnce({ ok: false, json: async () => ({ message: "Vous êtes déjà d'accord sur un prix." }) });
  await expect(makeOffer("t", "a1", "b1", 70)).rejects.toThrow("déjà d'accord");
  fetchMock.mockResolvedValueOnce({ ok: false, json: async () => Promise.reject(new Error()) });
  await expect(answerOffer("t", "o1", "accept")).rejects.toThrow("Réessayez");
});
