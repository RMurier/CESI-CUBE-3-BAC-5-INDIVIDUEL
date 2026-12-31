import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { CardPayment } from "../CardPayment";
import { useAuth } from "@/lib/auth-context";
import { getOrderPayment } from "@/lib/api/orders";
import { getStripe } from "@/lib/stripe";

jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));
jest.mock("@/lib/api/orders", () => ({ getOrderPayment: jest.fn() }));
jest.mock("@/lib/stripe", () => ({ getStripe: jest.fn() }));

const confirm = jest.fn();
const mount = jest.fn();
const destroy = jest.fn();
const loadActions = jest.fn();
const initCheckoutElementsSdk = jest.fn();

beforeEach(() => {
  jest.resetAllMocks();
  (useAuth as jest.Mock).mockReturnValue({ getToken: async () => "t" });
  (getOrderPayment as jest.Mock).mockResolvedValue({ publishableKey: "pk_test", clientSecret: "secret", paid: false });
  (getStripe as jest.Mock).mockResolvedValue({ initCheckoutElementsSdk });
  initCheckoutElementsSdk.mockReturnValue({ createPaymentElement: () => ({ mount, destroy }), loadActions });
  loadActions.mockResolvedValue({ type: "success", actions: { confirm } });
});

async function pay(): Promise<void> {
  const button: HTMLElement = screen.getByRole("button", { name: "Payer" });
  await waitFor(() => expect(button).toBeEnabled());
  fireEvent.click(button);
}

describe("CardPayment", () => {
  it("affiche les champs carte dans la page et paie sans redirection", async () => {
    confirm.mockResolvedValue({ type: "success" });
    const onPaid = jest.fn();
    const { unmount } = render(<CardPayment orderId="o1" onPaid={onPaid} />);
    await pay();

    await waitFor(() => expect(onPaid).toHaveBeenCalled());
    expect(mount).toHaveBeenCalled();
    expect(initCheckoutElementsSdk).toHaveBeenCalledWith(expect.objectContaining({ clientSecret: "secret" }));
    expect(confirm).toHaveBeenCalledWith({ redirect: "if_required" });
    unmount();
    expect(destroy).toHaveBeenCalled();
  });

  it("donne la carte de test à utiliser, sauf avec une vraie clé", async () => {
    (getOrderPayment as jest.Mock).mockResolvedValue({ publishableKey: "pk_test_1", clientSecret: "secret", paid: false });
    const { unmount }: { unmount: () => void } = render(<CardPayment orderId="o1" onPaid={jest.fn()} />);
    expect(await screen.findByText(/4000 0000 0000 0077/)).toBeInTheDocument();
    unmount();
    (getOrderPayment as jest.Mock).mockResolvedValue({ publishableKey: "pk_live_1", clientSecret: "secret", paid: false });
    render(<CardPayment orderId="o1" onPaid={jest.fn()} />);
    await waitFor(() => expect(screen.getByRole("button", { name: "Payer" })).toBeEnabled());
    expect(screen.queryByText(/Paiement de test/)).not.toBeInTheDocument();
  });

  it("affiche le refus de la carte et permet de réessayer", async () => {
    confirm.mockResolvedValue({ type: "error", error: { message: "Carte refusée" } });
    const onPaid = jest.fn();
    render(<CardPayment orderId="o1" onPaid={onPaid} />);
    await pay();

    expect(await screen.findByRole("alert")).toHaveTextContent("Carte refusée");
    expect(screen.getByRole("button", { name: "Payer" })).toBeEnabled();
    expect(onPaid).not.toHaveBeenCalled();
  });

  it("garde un message clair si la confirmation échoue", async () => {
    confirm.mockRejectedValue(new Error("network"));
    render(<CardPayment orderId="o1" onPaid={jest.fn()} />);
    await pay();
    expect(await screen.findByRole("alert")).toHaveTextContent("Le paiement n'a pas abouti");
  });

  it("n'affiche rien au vendeur", async () => {
    (getOrderPayment as jest.Mock).mockResolvedValue(null);
    const onPaid = jest.fn();
    render(<CardPayment orderId="o1" onPaid={onPaid} />);
    await waitFor(() => expect(screen.queryByRole("form")).not.toBeInTheDocument());
    expect(onPaid).not.toHaveBeenCalled();
  });

  it("explique qu'un délai dépassé oblige à recommencer", async () => {
    (getOrderPayment as jest.Mock).mockResolvedValue({ publishableKey: "pk_test", clientSecret: null, paid: false });
    render(<CardPayment orderId="o1" onPaid={jest.fn()} />);
    expect(await screen.findByRole("alert")).toHaveTextContent("délai de paiement est dépassé");
  });

  it("ne redemande pas de payer une commande déjà réglée", async () => {
    (getOrderPayment as jest.Mock).mockResolvedValue({ publishableKey: "pk_test", clientSecret: null, paid: true });
    const onPaid = jest.fn();
    render(<CardPayment orderId="o1" onPaid={onPaid} />);
    await waitFor(() => expect(onPaid).toHaveBeenCalled());
    expect(getStripe).not.toHaveBeenCalled();
  });

  it("signale un paiement impossible à charger", async () => {
    loadActions.mockResolvedValue({ type: "error", error: { message: "Session expirée" } });
    render(<CardPayment orderId="o1" onPaid={jest.fn()} />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Session expirée");
  });
});
