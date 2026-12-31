"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { BecomeSeller } from "@/components/BecomeSeller";
import { PersonalDataPanel } from "@/components/PersonalDataPanel";
import { useAuth } from "@/lib/auth-context";

export default function AccountPage() {
  const { auth, loading }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  if (loading || !auth) return <p className="text-sm text-muted">Chargement…</p>;

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <div>
        <h1 className="title">Mon compte</h1>
        <p className="mt-2 text-sm text-muted">
          {auth.displayName} ({auth.email})
        </p>
      </div>

      {auth.roles.includes("Seller") ? (
        <section className="panel flex flex-col gap-3">
          <h2 className="subtitle">Mes ventes</h2>
          <p className="text-sm text-muted">Vos articles, vos gains et votre RIB.</p>
          <div className="flex flex-wrap gap-3">
            <Link href="/mes-articles" className="btn">
              Mes articles
            </Link>
            <Link href="/portefeuille" className="btn-quiet">
              Mon portefeuille
            </Link>
          </div>
        </section>
      ) : (
        <BecomeSeller />
      )}

      <PersonalDataPanel />
    </div>
  );
}
