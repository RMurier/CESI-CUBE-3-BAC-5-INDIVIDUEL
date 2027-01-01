import { askPasswordReset, changeDisplayName, changePassword, resetPassword } from "../account";
import { getMyReputation, getReview, rateOrder } from "../orders";

const fetchMock: jest.Mock = jest.fn();
beforeEach(() => {
  fetchMock.mockReset();
  global.fetch = fetchMock as unknown as typeof fetch;
});

it("appelle les bonnes adresses, avec le jeton quand il le faut", async () => {
  fetchMock.mockResolvedValue({ ok: true, json: async () => ({ displayName: "Sacha" }) });
  await askPasswordReset("a@b.fr");
  await resetPassword("jeton", "secret");
  await changePassword("tok", "a", "b");
  await expect(changeDisplayName("tok", "Sacha")).resolves.toBe("Sacha");
  await getReview("tok", "o1");
  await rateOrder("tok", "o1", 5);
  await getMyReputation("tok");
  const calls: [string, RequestInit][] = fetchMock.mock.calls;
  expect(calls.map(([url]: [string, RequestInit]) => new URL(url).pathname)).toEqual([
    "/auth/forgot-password", "/auth/reset-password", "/me/password", "/me/profile", "/orders/o1/review", "/orders/o1/review", "/me/rating",
  ]);
  expect(calls[0][1].headers).not.toHaveProperty("Authorization");
  expect(calls[2][1].headers).toHaveProperty("Authorization", "Bearer tok");
});

it("transmet la raison d'un refus", async () => {
  fetchMock.mockResolvedValueOnce({ ok: false, status: 400, json: async () => ({ message: "Ce lien n'est plus valable." }) });
  await expect(resetPassword("x", "y")).rejects.toThrow("plus valable");
  fetchMock.mockResolvedValueOnce({ ok: false, status: 429 });
  await expect(askPasswordReset("x")).rejects.toThrow("dans une minute");
});
