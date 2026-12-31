import { HttpTransportType, HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from "@microsoft/signalr";
import { useEffect, useRef } from "react";
import { useAuth } from "./auth-context";

/** Attente avant chaque reconnexion, sans jamais abandonner. */
const RECONNECT_MS: number[] = [0, 2_000, 10_000, 30_000];
/** Filet de sécurité si la connexion en direct est coupée ou refusée par le réseau. */
const REFRESH_MS: number = 20_000;

/**
 * Appelle `onUpdate` au montage, à chaque message reçu, lu ou modéré en direct, puis régulièrement.
 * Le contenu est toujours relu par l'API : le direct ne sert que de signal.
 */
export function useChatUpdates(onUpdate: (token: string) => Promise<void>): void {
  const { auth, getToken }: ReturnType<typeof useAuth> = useAuth();
  const userId: string | undefined = auth?.userId;

  // Ces fonctions changent à chaque rendu : les garder en ref évite de reconnecter à chaque fois.
  const latest = useRef({ onUpdate, getToken });
  useEffect(() => {
    latest.current = { onUpdate, getToken };
  });

  useEffect(() => {
    if (!userId) return;

    async function refresh(): Promise<void> {
      if (document.hidden) return;
      connect();
      try {
        await latest.current.onUpdate(await latest.current.getToken());
      } catch {
        // Réseau ou session : onUpdate affiche ses propres erreurs, et le prochain passage réessaie.
      }
    }

    // WebSocket direct : pas d'étape de négociation, qui exigerait de retomber sur le même pod.
    const connection: HubConnection = new HubConnectionBuilder()
      .withUrl(process.env.NEXT_PUBLIC_CHAT_HUB_URL ?? "/hubs/chat", {
        accessTokenFactory: () => latest.current.getToken(),
        skipNegotiation: true,
        transport: HttpTransportType.WebSockets,
      })
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: ({ previousRetryCount }) => RECONNECT_MS[Math.min(previousRetryCount, RECONNECT_MS.length - 1)],
      })
      .configureLogging(LogLevel.None)
      .build();
    connection.on("MessageReceived", refresh);
    connection.on("MessageDeleted", refresh);
    connection.on("ConversationRead", refresh);
    connection.onreconnected(refresh);

    // La première connexion n'est pas réessayée par SignalR : chaque actualisation la relance si besoin.
    let started: Promise<void> = Promise.resolve();
    function connect(): void {
      if (connection.state !== HubConnectionState.Disconnected) return;
      started = connection.start().catch(() => undefined);
    }

    void refresh();
    const interval: ReturnType<typeof setInterval> = setInterval(refresh, REFRESH_MS);
    document.addEventListener("visibilitychange", refresh);
    return () => {
      clearInterval(interval);
      document.removeEventListener("visibilitychange", refresh);
      void started.then(() => connection.stop());
    };
  }, [userId]);
}
