import { deleteMyAccount, exportMyData } from "../personal-data";

const fetchMock: jest.Mock = jest.fn();
beforeEach(() => {
  fetchMock.mockReset();
  global.fetch = fetchMock as unknown as typeof fetch;
});

it("rassemble les données des quatre services, ou rien", async () => {
  fetchMock.mockResolvedValue({ ok: true, json: async () => ({ x: 1 }) });
  await expect(exportMyData("tok")).resolves.toEqual({ compte: { x: 1 }, articlesEtCommandes: { x: 1 }, messages: { x: 1 }, notifications: { x: 1 } });
  expect(fetchMock.mock.calls[0][1].headers.Authorization).toBe("Bearer tok");
  fetchMock.mockResolvedValueOnce({ ok: false });
  await expect(exportMyData("tok")).rejects.toThrow("toutes vos données");
});

it("supprime le compte, ou transmet la raison du refus", async () => {
  fetchMock.mockResolvedValueOnce({ ok: true });
  await expect(deleteMyAccount("tok", "secret")).resolves.toBeUndefined();
  expect(JSON.parse(fetchMock.mock.calls[0][1].body)).toEqual({ password: "secret" });
  fetchMock.mockResolvedValueOnce({ ok: false, status: 409, json: async () => ({ message: "Un achat n'est pas encore reçu." }) });
  await expect(deleteMyAccount("tok", "secret")).rejects.toThrow("pas encore reçu");
  fetchMock.mockResolvedValueOnce({ ok: false, status: 429 });
  await expect(deleteMyAccount("tok", "secret")).rejects.toThrow("dans une minute");
});
