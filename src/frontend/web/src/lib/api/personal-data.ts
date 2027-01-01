import { apiConfig } from "../config";

const SERVICES: readonly (readonly [string, string])[] = [
  ["compte", apiConfig.identity],
  ["articlesEtCommandes", apiConfig.catalog],
  ["messages", apiConfig.chat],
  ["notifications", apiConfig.notification],
];

/** Chaque service ne connaît que ses propres données : la copie complète est assemblée ici. Tout ou rien. */
export async function exportMyData(token: string): Promise<Record<string, unknown>> {
  const parts: [string, unknown][] = await Promise.all(
    SERVICES.map(async ([name, url]: readonly [string, string]): Promise<[string, unknown]> => {
      const res: Response = await fetch(`${url}/me/data`, { cache: "no-store", headers: { Authorization: `Bearer ${token}` } });
      if (!res.ok) throw new Error("Impossible de rassembler toutes vos données. Réessayez dans un instant.");
      return [name, await res.json()];
    }),
  );
  return Object.fromEntries(parts);
}

export async function deleteMyAccount(token: string, password: string): Promise<void> {
  const res: Response = await fetch(`${apiConfig.identity}/me/delete`, {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
    body: JSON.stringify({ password }),
  });
  if (res.ok) return;
  if (res.status === 429) throw new Error("Trop d'essais, réessayez dans une minute.");
  const body: { message?: string } | null = await res.json().catch(() => null);
  throw new Error(body?.message ?? "Impossible de supprimer votre compte.");
}
