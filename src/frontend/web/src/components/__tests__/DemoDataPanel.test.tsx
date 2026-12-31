import { fireEvent, render, screen } from "@testing-library/react";
import { DemoDataPanel } from "../DemoDataPanel";
import { createDemoData, type DemoOptions } from "@/lib/demo-data";

jest.mock("@/lib/demo-data", () => ({ createDemoData: jest.fn() }));
jest.mock("@/lib/auth-context", () => ({
  useAuth: () => ({ auth: { email: "moi@exemple.fr" }, getToken: async (): Promise<string> => "jeton" }),
}));

function submit(): void {
  render(<DemoDataPanel />);
  fireEvent.change(screen.getByLabelText(/Mot de passe des comptes de démo/), { target: { value: "motdepasse" } });
  fireEvent.submit(screen.getByRole("form"));
}

describe("DemoDataPanel", () => {
  it("lance la création avec le compte admin et affiche l'avancement", async () => {
    (createDemoData as jest.Mock).mockImplementation(async (options: DemoOptions): Promise<number> => {
      options.onProgress("Compte acheteur");
      return 0;
    });
    submit();
    expect(screen.getByRole("button")).toBeDisabled();
    expect(await screen.findByRole("status")).toHaveTextContent("Terminé");
    expect(screen.getByText("Compte acheteur")).toBeInTheDocument();
    expect(createDemoData).toHaveBeenCalledWith(
      expect.objectContaining({ adminToken: "jeton", adminEmail: "moi@exemple.fr", password: "motdepasse" }),
    );
    expect(screen.getByRole("button")).toBeEnabled();
  });

  it("signale les vendeurs qui ne peuvent pas encore vendre", async () => {
    (createDemoData as jest.Mock).mockResolvedValue(2);
    submit();
    expect(await screen.findByRole("alert")).toHaveTextContent("2 vendeur(s) ne peuvent pas encore vendre");
  });

  it("affiche la raison d'un arrêt", async () => {
    (createDemoData as jest.Mock).mockRejectedValue(new Error("Raison précise."));
    submit();
    expect(await screen.findByRole("alert")).toHaveTextContent("Arrêt : Raison précise.");
  });
});
