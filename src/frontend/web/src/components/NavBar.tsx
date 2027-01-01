"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { LanguageSwitch } from "@/components/LanguageSwitch";
import { MessagesLink } from "@/components/MessagesLink";
import { useAuth } from "@/lib/auth-context";
import { navLinkClass } from "@/lib/nav-link";
import { useI18n, type I18n } from "@/lib/i18n";

function NavLink({ href, label }: Readonly<{ href: string; label: string }>) {
  const active: boolean = usePathname() === href;
  return (
    <Link href={href} aria-current={active ? "page" : undefined} className={navLinkClass(active)}>
      {label}
    </Link>
  );
}

export function NavBar() {
  const { t }: I18n = useI18n();
  const { auth, logout }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const isSeller: boolean = auth?.roles?.includes("Seller") ?? false;

  function handleLogout(): void {
    logout();
    router.push("/");
  }

  return (
    <header className="border-b border-line bg-background">
      <nav aria-label={t("Navigation principale")} className="mx-auto flex max-w-7xl flex-wrap items-center gap-x-2 gap-y-2 px-4 py-3 sm:px-6">
        <Link href="/" className="font-bold tracking-tight sm:text-lg">
          Collector.shop
        </Link>

        <div className="order-last flex w-full items-center gap-x-5 overflow-x-auto text-sm whitespace-nowrap lg:order-none lg:ml-3 lg:w-auto lg:flex-1">
          <NavLink href="/" label={t("Catalogue")} />
          {auth && <NavLink href="/vendre" label={t("Vendre")} />}
          {auth && <NavLink href="/commandes" label={t("Mes commandes")} />}
          {auth && <MessagesLink />}
          {auth && <NavLink href="/notifications" label={t("Notifications")} />}
          {isSeller && <NavLink href="/portefeuille" label={t("Portefeuille")} />}
          {auth?.roles?.includes("Admin") && <NavLink href="/admin" label={t("Back-office")} />}
        </div>

        <div className="ml-auto flex items-center gap-2 text-sm sm:gap-3">
          <LanguageSwitch />
          {auth ? (
            <>
              <Link href="/compte" className="max-w-20 truncate sm:max-w-40 font-semibold hover:underline">
                {auth.displayName}
              </Link>
              <button type="button" onClick={handleLogout} className="btn-quiet btn-small">
                {t("Déconnexion")}
              </button>
            </>
          ) : (
            <>
              <Link href="/login" className="btn-quiet btn-small max-sm:px-2">
                {t("Connexion")}
              </Link>
              <Link href="/register" className="btn btn-small max-sm:px-2">
                {t("Inscription")}
              </Link>
            </>
          )}
        </div>
      </nav>
    </header>
  );
}
