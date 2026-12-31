import { apiConfig } from "../config";

async function send(path: string, method: "POST" | "PUT", body: Record<string, string>, fallback: string, token?: string): Promise<Response> {
  const res: Response = await fetch(`${apiConfig.identity}${path}`, {
    method,
    headers: { "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: JSON.stringify(body),
  });
  if (res.ok) return res;
  if (res.status === 429) throw new Error("Trop d'essais, réessayez dans une minute.");
  const error: { message?: string } | null = await res.json().catch(() => null);
  throw new Error(error?.message ?? fallback);
}

/** Réussit même si le compte n'existe pas : le serveur ne dit pas qui est inscrit. */
export async function askPasswordReset(email: string): Promise<void> {
  await send("/auth/forgot-password", "POST", { email }, "Impossible d'envoyer l'email. Réessayez.");
}

export async function resetPassword(resetToken: string, password: string): Promise<void> {
  await send("/auth/reset-password", "POST", { token: resetToken, password }, "Impossible de changer le mot de passe.");
}

export interface SessionTokens {
  accessToken: string;
  refreshToken: string;
}

/** Les autres appareils sont déconnectés ; celui-ci continue avec les jetons renvoyés. */
export async function changePassword(token: string, currentPassword: string, newPassword: string): Promise<SessionTokens> {
  const res: Response = await send("/me/password", "PUT", { currentPassword, newPassword }, "Impossible de changer le mot de passe.", token);
  return (await res.json()) as SessionTokens;
}

export async function changeDisplayName(token: string, displayName: string): Promise<string> {
  const res: Response = await send("/me/profile", "PUT", { displayName }, "Impossible de changer votre nom.", token);
  return ((await res.json()) as { displayName: string }).displayName;
}
