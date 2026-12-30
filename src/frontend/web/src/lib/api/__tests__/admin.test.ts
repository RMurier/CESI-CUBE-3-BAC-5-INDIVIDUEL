import { deleteCategory, deleteMessage, listUsers, removeArticle, suspendUser } from "../admin";

describe("admin api", () => {
  const fetchMock: jest.Mock = jest.fn();
  beforeEach(() => {
    fetchMock.mockReset();
    global.fetch = fetchMock as unknown as typeof fetch;
  });

  it("removeArticle fait un POST authentifié et accepte une réponse 204 sans corps", async () => {
    const json: jest.Mock = jest.fn();
    fetchMock.mockResolvedValue({ ok: true, status: 204, json });

    await expect(removeArticle("tok", "a1")).resolves.toBeUndefined();

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/admin\/articles\/a1\/remove$/);
    expect(init.method).toBe("POST");
    expect(init.headers.Authorization).toBe("Bearer tok");
    expect(json).not.toHaveBeenCalled();
  });

  it("deleteMessage et deleteCategory utilisent DELETE sur la bonne ressource", async () => {
    fetchMock.mockResolvedValue({ ok: true, status: 204, json: jest.fn() });

    await deleteMessage("tok", "m1");
    await deleteCategory("tok", "c1");

    expect(fetchMock.mock.calls[0][0]).toMatch(/\/admin\/messages\/m1$/);
    expect(fetchMock.mock.calls[0][1].method).toBe("DELETE");
    expect(fetchMock.mock.calls[1][0]).toMatch(/\/categories\/c1$/);
    expect(fetchMock.mock.calls[1][1].method).toBe("DELETE");
  });

  it("renvoie le JSON d'une réponse 200", async () => {
    fetchMock.mockResolvedValue({ ok: true, status: 200, json: async () => [{ id: "u1" }] });

    await expect(listUsers("tok")).resolves.toEqual([{ id: "u1" }]);
    expect(fetchMock.mock.calls[0][0]).toMatch(/\/admin\/users$/);
  });

  it("remonte le message du serveur, sinon le message par défaut", async () => {
    fetchMock.mockResolvedValueOnce({ ok: false, status: 409, json: async () => ({ message: "Un compte admin ne peut pas être suspendu." }) });
    await expect(suspendUser("tok", "u1")).rejects.toThrow("Un compte admin ne peut pas être suspendu.");

    fetchMock.mockResolvedValueOnce({ ok: false, status: 500, json: async () => { throw new Error("no body"); } });
    await expect(suspendUser("tok", "u1")).rejects.toThrow("Suspension impossible.");
  });
});
