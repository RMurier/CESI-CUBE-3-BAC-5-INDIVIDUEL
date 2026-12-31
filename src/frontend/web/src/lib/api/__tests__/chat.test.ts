import { getConversation, getUnreadCount, listConversations, markConversationRead, openConversation, sendMessage } from "../chat";

const fetchMock: jest.Mock = jest.fn();

function respond(body: unknown, ok: boolean = true): void {
  fetchMock.mockResolvedValue({ ok, json: async () => body });
}

describe("API du chat", () => {
  beforeEach(() => {
    fetchMock.mockReset();
    global.fetch = fetchMock;
  });

  it("ouvre une conversation et renvoie son identifiant", async () => {
    respond({ id: "c1" });
    expect(await openConversation("t", "a1")).toBe("c1");
    const [url, init]: [string, RequestInit] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/conversations$/);
    expect(init).toMatchObject({ method: "POST", body: '{"articleId":"a1"}' });
    expect(init.headers).toMatchObject({ Authorization: "Bearer t" });
  });

  it("lit la liste, le fil et le nombre de non lus", async () => {
    respond([]);
    expect(await listConversations("t")).toEqual([]);
    respond({ id: "c1" });
    expect(await getConversation("t", "c1")).toEqual({ id: "c1" });
    respond({ count: 3 });
    expect(await getUnreadCount("t")).toBe(3);
  });

  it("envoie un message et marque comme lu", async () => {
    respond({ id: "m1" });
    await sendMessage("t", "c1", "Bonjour");
    expect(fetchMock.mock.calls[0][0]).toMatch(/\/conversations\/c1\/messages$/);
    await markConversationRead("t", "c1", "m1");
    expect(fetchMock.mock.calls[1][0]).toMatch(/\/conversations\/c1\/read$/);
    expect(fetchMock.mock.calls[1][1].body).toBe('{"lastMessageId":"m1"}');
  });

  it("reprend le message d'erreur du serveur, sinon un message par défaut", async () => {
    respond({ message: "C'est votre propre article." }, false);
    await expect(openConversation("t", "a1")).rejects.toThrow("C'est votre propre article.");
    fetchMock.mockResolvedValue({ ok: false, json: () => Promise.reject(new Error("pas de corps")) });
    await expect(getConversation("t", "c1")).rejects.toThrow("Conversation introuvable.");
  });
});
