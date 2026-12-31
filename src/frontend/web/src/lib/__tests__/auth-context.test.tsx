import { act, render, renderHook, screen, waitFor } from "@testing-library/react";
import { AuthProvider, useAuth } from "../auth-context";

function makeToken(claims: object) {
  return `h.${btoa(JSON.stringify(claims))}.s`;
}
const token = makeToken({ sub: "u1", email: "a@b.c", display_name: "Alice", exp: 1 });

const fetchMock = jest.fn();
beforeEach(() => {
  fetchMock.mockReset();
  global.fetch = fetchMock as unknown as typeof fetch;
  localStorage.clear();
});

async function mount() {
  const hook = renderHook(() => useAuth(), { wrapper: AuthProvider });
  await waitFor(() => expect(hook.result.current.loading).toBe(false));
  return hook.result;
}

describe("AuthProvider", () => {
  it("useAuth hors provider lève une erreur", () => {
    const spy = jest.spyOn(console, "error").mockImplementation(() => {});
    expect(() => renderHook(() => useAuth())).toThrow("AuthProvider");
    spy.mockRestore();
  });

  it("restaure la session depuis localStorage", async () => {
    localStorage.setItem(
      "collector.auth",
      JSON.stringify({ token, userId: "u1", email: "a@b.c", displayName: "Alice", roles: [] }),
    );
    const r = await mount();
    expect(r.current.auth?.displayName).toBe("Alice");
  });

  it("ignore un stockage corrompu", async () => {
    localStorage.setItem("collector.auth", "{pas du json");
    const r = await mount();
    expect(r.current.auth).toBeNull();
  });

  it("login réussi persiste la session, logout l'efface", async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => ({ accessToken: token, roles: ["Buyer"] }) });
    const r = await mount();
    await act(() => r.current.login("a@b.c", "pw"));
    expect(r.current.auth?.displayName).toBe("Alice");
    expect(localStorage.getItem("collector.auth")).toContain("u1");
    act(() => r.current.logout());
    expect(r.current.auth).toBeNull();
    expect(localStorage.getItem("collector.auth")).toBeNull();
  });

  it("login: 401, autre erreur et jeton invalide", async () => {
    const r = await mount();
    fetchMock.mockResolvedValueOnce({ ok: false, status: 401 });
    await expect(r.current.login("a", "b")).rejects.toThrow("incorrect");
    fetchMock.mockResolvedValueOnce({ ok: false, status: 500 });
    await expect(r.current.login("a", "b")).rejects.toThrow("Connexion impossible.");
    fetchMock.mockResolvedValueOnce({ ok: true, json: async () => ({ accessToken: "nimporte" }) });
    await expect(r.current.login("a", "b")).rejects.toThrow("invalide");
  });

  it("register: 409, autre erreur, et succès enchaîné sur login", async () => {
    const r = await mount();
    fetchMock.mockResolvedValueOnce({ ok: false, status: 409 });
    await expect(r.current.register("a", "b", "c")).rejects.toThrow("existe déjà");
    fetchMock.mockResolvedValueOnce({ ok: false, status: 500 });
    await expect(r.current.register("a", "b", "c")).rejects.toThrow("Inscription impossible.");
    fetchMock
      .mockResolvedValueOnce({ ok: true })
      .mockResolvedValueOnce({ ok: true, json: async () => ({ accessToken: token }) });
    await act(() => r.current.register("a", "b", "c"));
    expect(r.current.auth?.displayName).toBe("Alice");
  });

  it("becomeSeller: refuse sans session, met à jour les rôles, gère l'échec", async () => {
    const r = await mount();
    await expect(r.current.becomeSeller()).rejects.toThrow("Connexion requise");
    fetchMock.mockResolvedValueOnce({ ok: true, json: async () => ({ accessToken: token, roles: [] }) });
    await act(() => r.current.login("a", "b"));
    fetchMock.mockResolvedValueOnce({ ok: true, json: async () => ({ roles: ["Buyer", "Seller"] }) });
    await act(() => r.current.becomeSeller());
    expect(r.current.auth?.roles).toContain("Seller");
    fetchMock.mockResolvedValueOnce({ ok: false });
    await expect(r.current.becomeSeller()).rejects.toThrow("devenir vendeur");
  });

  it("getToken rafraîchit un jeton expiré avec le refresh token et applique la rotation", async () => {
    const fresh = makeToken({ sub: "u1", email: "a@b.c", display_name: "Alice", exp: Math.floor(Date.now() / 1000) + 900 });
    fetchMock.mockResolvedValueOnce({ ok: true, json: async () => ({ accessToken: token, refreshToken: "r1", roles: [] }) });
    const r = await mount();
    await act(() => r.current.login("a", "b"));
    fetchMock.mockResolvedValueOnce({ ok: true, json: async () => ({ accessToken: fresh, refreshToken: "r2", roles: ["Buyer"] }) });
    let result = "";
    await act(async () => {
      result = await r.current.getToken();
    });
    expect(result).toBe(fresh);
    expect(r.current.auth?.refreshToken).toBe("r2");
  });

  it("getToken: refresh refusé = déconnexion", async () => {
    fetchMock.mockResolvedValueOnce({ ok: true, json: async () => ({ accessToken: token, refreshToken: "r1", roles: [] }) });
    const r = await mount();
    await act(() => r.current.login("a", "b"));
    fetchMock.mockResolvedValueOnce({ ok: false, status: 401 });
    await act(async () => {
      await expect(r.current.getToken()).rejects.toThrow("Session expirée");
    });
    expect(r.current.auth).toBeNull();
  });

  it("getToken: débit limité = la session est gardée", async () => {
    fetchMock.mockResolvedValueOnce({ ok: true, json: async () => ({ accessToken: token, refreshToken: "r1", roles: [] }) });
    const r: { current: ReturnType<typeof useAuth> } = await mount();
    await act(() => r.current.login("a", "b"));
    fetchMock.mockResolvedValueOnce({ ok: false, status: 429 });
    await act(async () => {
      await expect(r.current.getToken()).rejects.toThrow("Trop de demandes");
    });
    expect(r.current.auth?.refreshToken).toBe("r1");
  });

  describe("plusieurs onglets", () => {
    const fresh: string = makeToken({ sub: "u1", exp: Math.floor(Date.now() / 1000) + 900 });
    const expired: object = { token, refreshToken: "r1", userId: "u1", email: "a@b.c", displayName: "Alice", roles: [] };

    async function mountExpired(): Promise<{ current: ReturnType<typeof useAuth> }> {
      fetchMock.mockResolvedValue({ ok: true, status: 204 });
      localStorage.setItem("collector.auth", JSON.stringify(expired));
      return mount();
    }
    const refreshCalls = (): unknown[] => fetchMock.mock.calls.filter(([url]: [string]) => url.endsWith("/auth/refresh"));

    it("reprend le jeton renouvelé par un autre onglet au lieu de rejouer l'ancien", async () => {
      const r: { current: ReturnType<typeof useAuth> } = await mountExpired();
      localStorage.setItem("collector.auth", JSON.stringify({ ...expired, token: fresh, refreshToken: "r2" }));
      await act(async () => {
        expect(await r.current.getToken()).toBe(fresh);
      });
      expect(refreshCalls()).toHaveLength(0);
      expect(r.current.auth?.refreshToken).toBe("r2");
    });

    it("n'agit pas au nom d'un autre compte connecté entre-temps", async () => {
      const r: { current: ReturnType<typeof useAuth> } = await mountExpired();
      localStorage.setItem("collector.auth", JSON.stringify({ ...expired, token: fresh, userId: "u2" }));
      await act(async () => {
        await expect(r.current.getToken()).rejects.toThrow("autre onglet");
      });
      expect(r.current.auth?.userId).toBe("u2");
    });

    it("suit la déconnexion faite dans un autre onglet", async () => {
      const r: { current: ReturnType<typeof useAuth> } = await mountExpired();
      act(() => {
        window.dispatchEvent(new StorageEvent("storage", { key: "collector.auth", newValue: null }));
      });
      expect(r.current.auth).toBeNull();
    });
  });

  describe("compte suspendu", () => {
    type Session = { current: ReturnType<typeof useAuth> };
    const message: string = "Votre compte est suspendu. Contact : x";
    const suspended = (): Promise<object> => Promise.resolve({ ok: false, status: 403, json: async () => ({ message }) });
    const active = (): Promise<object> => Promise.resolve({ ok: true, status: 204 });

    // Jeton d'accès déjà expiré : la vérification ne doit pas en dépendre.
    beforeEach(() => {
      localStorage.setItem(
        "collector.auth",
        JSON.stringify({ token, refreshToken: "r1", userId: "u1", email: "a@b.c", displayName: "Alice", roles: [] }),
      );
    });
    afterEach(() => jest.useRealTimers());

    it("voit le message du serveur à la connexion", async () => {
      localStorage.clear();
      const r: Session = await mount();
      fetchMock.mockImplementation(suspended);
      await expect(r.current.login("a", "b")).rejects.toThrow(message);
    });

    it("est déconnecté dès l'ouverture du site, avec le message", async () => {
      fetchMock.mockImplementation(suspended);
      render(<AuthProvider>contenu</AuthProvider>);
      expect(await screen.findByRole("alert")).toHaveTextContent(message);
      expect(localStorage.getItem("collector.auth")).toBeNull();
      expect(fetchMock.mock.calls[0][0]).toContain("/auth/session");
    });

    it("est déconnecté pendant qu'il navigue", async () => {
      jest.useFakeTimers();
      fetchMock.mockImplementation(active);
      render(<AuthProvider>contenu</AuthProvider>);
      await act(async () => {});
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
      fetchMock.mockImplementation(suspended);
      await act(() => jest.advanceTimersByTimeAsync(30_000));
      expect(screen.getByRole("alert")).toHaveTextContent(message);
    });

    it("est déconnecté au retour sur l'onglet", async () => {
      fetchMock.mockImplementation(active);
      render(<AuthProvider>contenu</AuthProvider>);
      await waitFor(() => expect(fetchMock).toHaveBeenCalled());
      fetchMock.mockImplementation(suspended);
      act(() => void document.dispatchEvent(new Event("visibilitychange")));
      expect(await screen.findByRole("alert")).toHaveTextContent(message);
    });

    it("voit le message si c'est le renouvellement du jeton qui échoue", async () => {
      fetchMock.mockImplementation(active);
      const r: Session = await mount();
      fetchMock.mockImplementation(suspended);
      await act(() => expect(r.current.getToken()).rejects.toThrow(message));
      expect(r.current.auth).toBeNull();
      expect(screen.getByRole("alert")).toHaveTextContent(message);
    });

    it.each([
      ["compte actif", active],
      ["panne du serveur", () => Promise.resolve({ ok: false, status: 502 })],
      ["réseau coupé", () => Promise.reject(new Error("réseau"))],
    ] as [string, () => Promise<object>][])("garde la session (%s)", async (_: string, answer: () => Promise<object>) => {
      fetchMock.mockImplementation(answer);
      const r: Session = await mount();
      await waitFor(() => expect(fetchMock).toHaveBeenCalled());
      await act(async () => {});
      expect(r.current.auth?.userId).toBe("u1");
    });
  });
});
