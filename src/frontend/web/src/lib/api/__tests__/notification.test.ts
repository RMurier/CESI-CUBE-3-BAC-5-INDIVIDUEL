import { getPreferences, savePreferences, listNotifications, markRead, subscribe } from "../notification";

type FetchCall = [string, RequestInit & { headers: Record<string, string>; body?: string }];

const fetchMock: jest.Mock = jest.fn();
beforeEach(() => {
  fetchMock.mockReset();
  global.fetch = fetchMock as unknown as typeof fetch;
});

describe("notification api", () => {
  it("subscribe envoie le jeton et le mot-clé, sans userId", async () => {
    fetchMock.mockResolvedValue({ ok: true });
    await subscribe("tok", "figurine");
    const [url, init]: FetchCall = fetchMock.mock.calls[0];
    expect(url).toContain("/subscriptions");
    expect(init.headers.Authorization).toBe("Bearer tok");
    expect(JSON.parse(init.body as string)).toEqual({ keyword: "figurine" });
  });

  it("subscribe échoue si la réponse n'est pas ok", async () => {
    fetchMock.mockResolvedValue({ ok: false, json: async () => ({}) });
    await expect(subscribe("tok", "x")).rejects.toThrow("abonnement");
  });

  it("listNotifications envoie le jeton et renvoie le JSON", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => [{ id: "n1" }] });
    await expect(listNotifications("tok", "u1")).resolves.toEqual([{ id: "n1" }]);
    const [url, init]: FetchCall = fetchMock.mock.calls[0];
    expect(url).toContain("/notifications/u1");
    expect(init.headers.Authorization).toBe("Bearer tok");
  });

  it("listNotifications échoue si la réponse n'est pas ok", async () => {
    fetchMock.mockResolvedValue({ ok: false });
    await expect(listNotifications("tok", "u1")).rejects.toThrow("notifications");
  });

  it("markRead appelle l'endpoint read avec le jeton", async () => {
    fetchMock.mockResolvedValue({ ok: true });
    await markRead("tok", "n1");
    const [url, init]: FetchCall = fetchMock.mock.calls[0];
    expect(url).toContain("/notifications/n1/read");
    expect(init.method).toBe("POST");
    expect(init.headers.Authorization).toBe("Bearer tok");
  });

  it("markRead échoue si la réponse n'est pas ok", async () => {
    fetchMock.mockResolvedValue({ ok: false });
    await expect(markRead("tok", "n1")).rejects.toThrow("lue");
  });

  it("lit et enregistre les choix de notification", async () => {
    const choices = { interests: { onSite: true, email: "Daily" as const }, offers: { onSite: false, email: "Never" as const } };
    const mock: jest.Mock = jest.fn().mockResolvedValue({ ok: true, json: async () => choices });
    global.fetch = mock as unknown as typeof fetch;
    await expect(getPreferences("t")).resolves.toEqual(choices);
    await savePreferences("t", choices);
    expect(mock.mock.calls[1][1]).toMatchObject({ method: "PUT", body: JSON.stringify(choices) });
    mock.mockResolvedValue({ ok: false });
    await expect(getPreferences("t")).rejects.toThrow("Impossible de charger");
    await expect(savePreferences("t", choices)).rejects.toThrow("pas été enregistrés");
  });
});
