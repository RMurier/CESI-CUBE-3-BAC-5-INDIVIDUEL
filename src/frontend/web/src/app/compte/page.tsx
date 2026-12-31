"use client";

import { useEffect, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import Link from "next/link";
import { useAuth } from "@/lib/auth-context";
import { createShop, listMyShops, type MyShop } from "@/lib/api/catalog";

export default function AccountPage() {
  const { auth, loading, becomeSeller, getToken } = useAuth();
  const router = useRouter();

  const [becoming, setBecoming] = useState(false);
  const [becomeError, setBecomeError] = useState<string | null>(null);

  const [shopName, setShopName] = useState("");
  const [shopDescription, setShopDescription] = useState("");
  const [creatingShop, setCreatingShop] = useState(false);
  const [shopError, setShopError] = useState<string | null>(null);
  const [shops, setShops] = useState<MyShop[] | null>(null);
  const [shopsError, setShopsError] = useState<string | null>(null);

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  const isSeller: boolean = auth?.roles.includes("Seller") ?? false;
  function loadShops(): Promise<void> {
    return getToken()
      .then(listMyShops)
      .then((loaded: MyShop[]) => {
        setShops(loaded);
        setShopsError(null);
      })
      .catch((err: Error) => setShopsError(err.message));
  }

  useEffect(() => {
    if (isSeller) void loadShops();
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [isSeller]);

  if (loading || !auth) return <p className="text-sm text-muted">Chargement…</p>;

  async function handleBecomeSeller() {
    setBecomeError(null);
    setBecoming(true);
    try {
      await becomeSeller();
    } catch (err) {
      setBecomeError(err instanceof Error ? err.message : "Impossible de devenir vendeur.");
    } finally {
      setBecoming(false);
    }
  }

  async function handleCreateShop(event: FormEvent) {
    event.preventDefault();
    setShopError(null);
    setCreatingShop(true);
    try {
      await createShop(await getToken(), shopName, shopDescription);
      setShopName("");
      setShopDescription("");
      await loadShops();
    } catch (err) {
      setShopError(err instanceof Error ? err.message : "Impossible de créer la boutique.");
    } finally {
      setCreatingShop(false);
    }
  }

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-10">
      <div>
        <h1 className="title">Mon espace</h1>
        <p className="mt-2 text-sm text-muted">
          {auth.displayName} ({auth.email}), rôles : {auth.roles.join(", ")}
        </p>
      </div>

      {!isSeller && (
        <section className="flex flex-col gap-3 panel">
          <h2 className="subtitle">Devenir vendeur</h2>
          <p className="text-sm text-muted">
            Créez des boutiques virtuelles et publiez des articles après inscription vendeur.
          </p>
          {becomeError && <p className="alert">{becomeError}</p>}
          <button
            onClick={handleBecomeSeller}
            disabled={becoming}
            className="btn"
          >
            {becoming ? "En cours…" : "Devenir vendeur"}
          </button>
        </section>
      )}

      {isSeller && (
        <section className="flex flex-col gap-6">
          <div className="flex flex-col gap-3 panel">
            <h2 className="subtitle">Mon argent</h2>
            <p className="text-sm text-muted">
              Enregistrez votre RIB pour pouvoir vendre, suivez vos gains et virez-les sur votre compte.
            </p>
            <Link href="/portefeuille" className="btn">
              Ouvrir mon portefeuille
            </Link>
          </div>
          <div className="flex flex-col gap-3 panel">
            <h2 className="subtitle">Créer une boutique</h2>
            <form onSubmit={handleCreateShop} className="flex flex-col gap-3">
              <label className="label">
                Nom{" "}
                <input
                  required
                  value={shopName}
                  onChange={(e) => setShopName(e.target.value)}
                  className="field"
                />
              </label>
              <label className="label">
                Description (optionnelle){" "}
                <textarea
                  value={shopDescription}
                  onChange={(e) => setShopDescription(e.target.value)}
                  className="field"
                />
              </label>
              {shopError && <p className="alert">{shopError}</p>}
              <button
                type="submit"
                disabled={creatingShop}
                className="btn"
              >
                {creatingShop ? "Création…" : "Créer la boutique"}
              </button>
            </form>
          </div>

          <div className="flex flex-col gap-3">
            <h2 className="subtitle">Mes boutiques</h2>
            {shopsError && (
              <p role="alert" className="alert">
                {shopsError}
              </p>
            )}
            {!shops && !shopsError && <p className="text-sm text-muted">Chargement…</p>}
            {shops?.length === 0 && (
              <p className="text-sm text-muted">Aucune boutique créée pour l&apos;instant.</p>
            )}
            {shops && shops.length > 0 && (
              <ul className="flex flex-col gap-2">
                {shops.map((shop: MyShop) => (
                  <li key={shop.id}>
                    <Link
                      href={`/boutiques/${shop.id}`}
                      className="row block font-semibold"
                    >
                      {shop.name}{" "}
                      <span className="text-sm text-muted">
                        ({shop.articleCount} {shop.articleCount > 1 ? "articles" : "article"})
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </section>
      )}
    </div>
  );
}
