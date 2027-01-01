"use client";

import { createContext, useContext, useEffect, useRef, useState, type ReactNode } from "react";
import { apiConfig } from "./config";
import { decodeJwt } from "./jwt";
import { useI18n, type I18n } from "@/lib/i18n";

export interface AuthState {
  token: string;
  refreshToken?: string;
  userId: string;
  email: string;
  displayName: string;
  roles: string[];
}

interface AuthContextValue {
  auth: AuthState | null;
  loading: boolean;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, password: string, displayName: string) => Promise<void>;
  becomeSeller: () => Promise<void>;
  /** Renvoie un access token valide, en le rafraîchissant (rotation) s'il expire dans moins de 30 s. */
  getToken: () => Promise<string>;
  /** Après un changement de nom ou de mot de passe. Un jeton vide force son renouvellement au prochain appel. */
  updateSession: (changes: Partial<Pick<AuthState, "token" | "refreshToken" | "displayName">>) => void;
  logout: () => void;
}

/** Délai maximal avant qu'une session ouverte apprenne la suspension de son compte. */
const SESSION_CHECK_MS = 30_000;
const STORAGE_KEY = "collector.auth";
const AuthContext = createContext<AuthContextValue | null>(null);

/** Identity répond 403 avec le message à afficher quand le compte est suspendu. */
async function suspensionMessage(res: Response): Promise<string> {
  const body: { message?: string } | null = await res.json().catch(() => null);
  return body?.message ?? "Votre compte est suspendu.";
}

function isFresh(token: string): boolean {
  return (decodeJwt(token)?.exp ?? 0) * 1000 - Date.now() > 30_000;
}

/** Un seul onglet à la fois : un jeton de renouvellement rejoué ferait révoquer toutes les sessions du compte. */
async function withRefreshLock(action: () => Promise<string>): Promise<string> {
  return navigator.locks ? await navigator.locks.request(STORAGE_KEY, action) : await action();
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const { t }: I18n = useI18n();
  const [auth, setAuth] = useState<AuthState | null>(null);
  const [loading, setLoading] = useState(true);
  const [suspension, setSuspension] = useState<string | null>(null);
  const authRef = useRef<AuthState | null>(null);
  const refreshing = useRef<Promise<string> | null>(null);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      // Hydratation volontairement différée au montage (pas dans l'initialiseur de useState) :
      // localStorage n'existe pas pendant le rendu serveur, le lire plus tôt provoquerait un
      // mismatch d'hydratation entre le HTML serveur et le premier rendu client.
      if (raw) {
        const stored = JSON.parse(raw) as AuthState;
        authRef.current = stored;
        // eslint-disable-next-line react-hooks/set-state-in-effect
        setAuth(stored);
      }
    } catch {
      // stockage indisponible : on repart simplement sans session persistée.
    } finally {
      setLoading(false);
    }
  }, []);

  // Connexion, déconnexion ou renouvellement dans un autre onglet : cet onglet suit.
  useEffect(() => {
    function handleStorage(event: StorageEvent): void {
      if (event.key !== STORAGE_KEY) return;
      try {
        const next: AuthState | null = event.newValue ? (JSON.parse(event.newValue) as AuthState) : null;
        authRef.current = next;
        setAuth(next);
      } catch {
        // Contenu illisible : on garde la session de cet onglet.
      }
    }
    window.addEventListener("storage", handleStorage);
    return () => window.removeEventListener("storage", handleStorage);
  }, []);

  /** Session enregistrée, éventuellement renouvelée par un autre onglet ; à défaut de stockage, celle de cet onglet. */
  function readStored(fallback: AuthState): AuthState | null {
    try {
      const raw: string | null = localStorage.getItem(STORAGE_KEY);
      return raw ? (JSON.parse(raw) as AuthState) : null;
    } catch {
      return fallback;
    }
  }

  function persist(next: AuthState | null) {
    authRef.current = next;
    setAuth(next);
    try {
      if (next) localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
      else localStorage.removeItem(STORAGE_KEY);
    } catch {
      // idem : pas bloquant pour la session en cours.
    }
  }

  // Un compte suspendu est déconnecté même s'il ne fait que consulter des pages publiques.
  const loggedIn: boolean = auth !== null;
  useEffect(() => {
    if (!loggedIn) return;

    async function checkSession(): Promise<void> {
      const current: AuthState | null = authRef.current;
      if (!current?.refreshToken || document.hidden) return;
      try {
        const res: Response = await fetch(`${apiConfig.identity}/auth/session`, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ refreshToken: current.refreshToken }),
        });
        if (res.status !== 403 || authRef.current?.userId !== current.userId) return;
        const message: string = await suspensionMessage(res);
        persist(null);
        setSuspension(message);
      } catch {
        // Réseau coupé : on revérifiera au prochain passage.
      }
    }

    void checkSession();
    const interval: ReturnType<typeof setInterval> = setInterval(checkSession, SESSION_CHECK_MS);
    document.addEventListener("visibilitychange", checkSession);
    return () => {
      clearInterval(interval);
      document.removeEventListener("visibilitychange", checkSession);
    };
  }, [loggedIn]);

  async function login(email: string, password: string) {
    setSuspension(null);
    const res = await fetch(`${apiConfig.identity}/auth/login`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ email, password }),
    });
    if (res.status === 403) throw new Error(await suspensionMessage(res));
    if (!res.ok) {
      throw new Error(res.status === 401 ? "Email ou mot de passe incorrect." : "Connexion impossible.");
    }
    const data = await res.json();
    const decoded = decodeJwt(data.accessToken);
    if (!decoded) throw new Error("Jeton reçu invalide.");
    persist({
      token: data.accessToken,
      refreshToken: data.refreshToken,
      userId: decoded.sub,
      email: decoded.email,
      displayName: decoded.display_name,
      roles: data.roles ?? [],
    });
  }

  async function register(email: string, password: string, displayName: string) {
    const res = await fetch(`${apiConfig.identity}/auth/register`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ email, password, displayName }),
    });
    if (!res.ok) {
      throw new Error(res.status === 409 ? "Un compte existe déjà avec cet email." : "Inscription impossible.");
    }
    await login(email, password);
  }

  async function becomeSeller() {
    if (!auth) throw new Error("Connexion requise.");
    const token = await getToken();
    const res = await fetch(`${apiConfig.identity}/auth/become-seller`, {
      method: "POST",
      headers: { Authorization: `Bearer ${token}` },
    });
    if (!res.ok) throw new Error("Impossible de devenir vendeur.");
    const data = await res.json();
    const current: AuthState = authRef.current ?? auth;
    // Le jeton en cours ne porte pas encore le rôle vendeur : le vider force son renouvellement au prochain appel.
    persist({ ...current, token: current.refreshToken ? "" : current.token, roles: data.roles ?? auth.roles });
  }

  async function getToken(): Promise<string> {
    const known: AuthState | null = authRef.current;
    if (!known) throw new Error("Connexion requise.");
    if (isFresh(known.token) || !known.refreshToken) return known.token;

    // Une seule requête de refresh à la fois : le jeton est à usage unique (rotation côté serveur).
    refreshing.current ??= withRefreshLock(async (): Promise<string> => {
      const current: AuthState | null = readStored(known);
      if (current?.userId !== known.userId) {
        persist(current);
        throw new Error("Votre session a changé dans un autre onglet.");
      }
      if (isFresh(current.token)) {
        persist(current);
        return current.token;
      }
      const res = await fetch(`${apiConfig.identity}/auth/refresh`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken: current.refreshToken }),
      });
      if (res.status === 403) {
        const message: string = await suspensionMessage(res);
        persist(null);
        setSuspension(message);
        throw new Error(message);
      }
      // Débit limité : le jeton de renouvellement reste valable, la session aussi.
      if (res.status === 429) throw new Error("Trop de demandes en même temps, réessayez dans une minute.");
      if (!res.ok) {
        persist(null);
        throw new Error("Session expirée, veuillez vous reconnecter.");
      }
      const data = await res.json();
      persist({ ...current, token: data.accessToken, refreshToken: data.refreshToken, roles: data.roles ?? current.roles });
      return data.accessToken as string;
    }).finally(() => {
      refreshing.current = null;
    });
    return refreshing.current;
  }

  function updateSession(changes: Partial<AuthState>): void {
    if (authRef.current) persist({ ...authRef.current, ...changes });
  }

  function logout() {
    const refreshToken = auth?.refreshToken;
    if (refreshToken) {
      // Révocation côté serveur, best effort : la session locale est effacée quoi qu'il arrive.
      fetch(`${apiConfig.identity}/auth/logout`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken }),
      }).catch(() => {});
    }
    persist(null);
  }

  return (
    <AuthContext.Provider value={{ auth, loading, login, register, becomeSeller, getToken, updateSession, logout }}>
      {suspension && (
        <p role="alert" className="bg-red-700 px-4 py-3 text-center text-sm text-white">
          {t(suspension)}
        </p>
      )}
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth doit être utilisé à l'intérieur de <AuthProvider>.");
  return ctx;
}
