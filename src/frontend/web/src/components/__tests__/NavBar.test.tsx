import { fireEvent, render, screen, type RenderResult } from "@testing-library/react";
import { NavBar } from "../NavBar";
import { useAuth } from "@/lib/auth-context";

const push = jest.fn();
jest.mock("next/navigation", () => ({ useRouter: () => ({ push }), usePathname: () => "/" }));
jest.mock("@/lib/auth-context", () => ({ useAuth: jest.fn() }));

jest.mock("@/components/MessagesLink", () => ({ MessagesLink: () => null }));

describe("NavBar", () => {
  it("affiche connexion / inscription pour un visiteur", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: null, logout: jest.fn() });
    render(<NavBar />);
    expect(screen.getByText("Connexion")).toBeInTheDocument();
    expect(screen.getByText("Inscription")).toBeInTheDocument();
    expect(screen.queryByText("Notifications")).not.toBeInTheDocument();
  });

  it("propose le portefeuille aux vendeurs seulement", () => {
    (useAuth as jest.Mock).mockReturnValue({ auth: { displayName: "Alice", roles: ["Buyer"] }, logout: jest.fn() });
    const { rerender }: RenderResult = render(<NavBar />);
    expect(screen.queryByRole("link", { name: "Portefeuille" })).not.toBeInTheDocument();
    (useAuth as jest.Mock).mockReturnValue({ auth: { displayName: "Alice", roles: ["Buyer", "Seller"] }, logout: jest.fn() });
    rerender(<NavBar />);
    expect(screen.getByRole("link", { name: "Portefeuille" })).toHaveAttribute("href", "/portefeuille");
  });

  it("affiche le nom et déconnecte puis redirige", () => {
    const logout = jest.fn();
    (useAuth as jest.Mock).mockReturnValue({ auth: { displayName: "Alice" }, logout });
    render(<NavBar />);
    expect(screen.getByText("Notifications")).toBeInTheDocument();
    fireEvent.click(screen.getByText("Déconnexion"));
    expect(logout).toHaveBeenCalled();
    expect(push).toHaveBeenCalledWith("/");
  });
});
