"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { ArticleForm } from "@/components/ArticleForm";
import { BecomeSeller } from "@/components/BecomeSeller";
import { useAuth } from "@/lib/auth-context";
import { useI18n, type I18n } from "@/lib/i18n";

export default function SellPage() {
  const { t }: I18n = useI18n();
  const { auth, loading }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  if (loading || !auth) return <p className="text-sm text-muted">{t("Chargement…")}</p>;
  const isSeller: boolean = auth.roles.includes("Seller");

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="title">{t("Vendre un article")}</h1>
        {isSeller && (
          <Link href="/mes-articles" className="link text-sm">
            {t("Voir mes articles")}
          </Link>
        )}
      </div>
      {isSeller ? <ArticleForm /> : <BecomeSeller />}
    </div>
  );
}
