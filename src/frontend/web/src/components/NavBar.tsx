"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { MessagesLink } from "@/components/MessagesLink";
import { useAuth } from "@/lib/auth-context";
import { navLinkClass } from "@/lib/nav-link";

function NavLink({ href, label }: Readonly<{ href: string; label: string }>) {
  const active: boolean = usePathname() === href;
  return (
    <Link href={href} aria-current={active ? "page" : undefined} className={navLinkClass(active)}>
      {label}
    </Link>
  );
}

export function NavBar() {
  const { auth, logout }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const isSeller: boolean = auth?.roles?.includes("Seller") ?? false;

  function handleLogout(): void {
    logout();
    router.push("/");
  }

  return (
    <header className="border-b-2 border-line bg-background">
      <nav aria-label="Navigation principale" className="mx-auto flex max-w-7xl flex-wrap items-center gap-x-3 gap-y-2 px-4 py-3 sm:px-6">
        <Link href="/" className="rounded-md bg-sun px-2 py-1.5 text-base leading-none sm:px-3 sm:text-xl font-extrabold tracking-tight text-ink [font-stretch:118%]">
          Collector.shop
        </Link>

        <div className="order-last flex w-full items-center gap-x-5 overflow-x-auto text-sm whitespace-nowrap lg:order-none lg:ml-3 lg:w-auto lg:flex-1">
          <NavLink href="/" label="Catalogue" />
          {auth && <NavLink href="/commandes" label="Mes commandes" />}
          {auth && <MessagesLink />}
          {auth && <NavLink href="/notifications" label="Notifications" />}
          {isSeller && <NavLink href="/portefeuille" label="Portefeuille" />}
          {auth?.roles?.includes("Admin") && <NavLink href="/admin" label="Back-office" />}
        </div>

        <div className="ml-auto flex items-center gap-3 text-sm">
          {auth ? (
            <>
              <Link href="/compte" className="max-w-20 truncate sm:max-w-40 font-semibold hover:underline">
                {auth.displayName}
              </Link>
              <button type="button" onClick={handleLogout} className="btn-quiet btn-small">
                Déconnexion
              </button>
            </>
          ) : (
            <>
              <Link href="/login" className="btn-quiet btn-small">
                Connexion
              </Link>
              <Link href="/register" className="btn btn-small">
                Inscription
              </Link>
            </>
          )}
        </div>
      </nav>
    </header>
  );
}
