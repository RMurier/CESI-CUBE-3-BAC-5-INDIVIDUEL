import { act, renderHook, waitFor } from "@testing-library/react";
import { useAuth } from "../auth-context";
import { useChatUpdates } from "../use-chat-updates";

const handlers: Record<string, () => Promise<void>> = {};
const connection: Record<string, jest.Mock | string> & { start: jest.Mock; stop: jest.Mock } = {
  state: "Disconnected",
  on: jest.fn((name: string, handler: () => Promise<void>) => {
    handlers[name] = handler;
  }),
  onreconnected: jest.fn(),
  start: jest.fn(),
  stop: jest.fn(),
};
const withUrl: jest.Mock = jest.fn();

jest.mock("@microsoft/signalr", () => ({
  HttpTransportType: { WebSockets: 1 },
  HubConnectionState: { Disconnected: "Disconnected" },
  LogLevel: { None: 6 },
  HubConnectionBuilder: class {
    withUrl(...args: unknown[]) {
      withUrl(...args);
      return this;
    }
    withAutomaticReconnect() {
      return this;
    }
    configureLogging() {
      return this;
    }
    build() {
      return connection;
    }
  },
}));
jest.mock("../auth-context", () => ({ useAuth: jest.fn() }));

describe("useChatUpdates", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    connection.start.mockResolvedValue(undefined);
    (useAuth as jest.Mock).mockReturnValue({ auth: { userId: "u1" }, getToken: async () => "jeton" });
  });

  it("actualise au montage puis à chaque message, et se déconnecte à la fin", async () => {
    const onUpdate: jest.Mock = jest.fn().mockResolvedValue(undefined);
    const { unmount }: { unmount: () => void } = renderHook(() => useChatUpdates(onUpdate));
    await waitFor(() => expect(onUpdate).toHaveBeenCalledWith("jeton"));
    expect(withUrl).toHaveBeenCalledWith("/hubs/chat", expect.objectContaining({ skipNegotiation: true }));
    expect(await withUrl.mock.calls[0][1].accessTokenFactory()).toBe("jeton");

    await act(() => handlers.MessageReceived());
    expect(onUpdate).toHaveBeenCalledTimes(2);
    await act(() => handlers.MessageDeleted());
    expect(onUpdate).toHaveBeenCalledTimes(3);

    unmount();
    await waitFor(() => expect(connection.stop).toHaveBeenCalled());
  });

  it("continue d'actualiser si la connexion en direct est refusée", async () => {
    connection.start.mockRejectedValue(new Error("refusée"));
    const onUpdate: jest.Mock = jest.fn().mockRejectedValue(new Error("réseau"));
    renderHook(() => useChatUpdates(onUpdate));
    await waitFor(() => expect(onUpdate).toHaveBeenCalledTimes(1));
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await waitFor(() => expect(onUpdate).toHaveBeenCalledTimes(2));
    expect(connection.start).toHaveBeenCalledTimes(2);
  });

  it("ne se connecte pas pour un visiteur", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, getToken: jest.fn() });
    renderHook(() => useChatUpdates(jest.fn()));
    expect(connection.start).not.toHaveBeenCalled();
  });
});
