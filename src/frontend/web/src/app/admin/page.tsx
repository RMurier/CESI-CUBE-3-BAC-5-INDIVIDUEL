"use client";

import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { useRouter } from "next/navigation";
import { ArticleReviewPanel } from "@/components/ArticleReviewPanel";
import { DataResetPanel } from "@/components/DataResetPanel";
import { DemoDataPanel } from "@/components/DemoDataPanel";
import { useAuth } from "@/lib/auth-context";
import { isDemoDataEnabled } from "@/lib/demo-data";
import { createCategory, listCategories, type Category } from "@/lib/api/catalog";
import {
  deleteCategory,
  deleteMessage,
  listAdminArticles,
  listRecentMessages,
  listUsers,
  reactivateUser,
  removeArticle,
  suspendUser,
  type AdminArticle,
  type AdminArticleStatus,
  type AdminChatMessage,
  type AdminUser,
} from "@/lib/api/admin";
import { useI18n, type I18n } from "@/lib/i18n";
import { translateMessage } from "@/lib/i18n/translate";

type Tab = "categories" | "articles" | "users" | "moderation" | "demo";

const TABS: { id: Tab; label: string }[] = [
  { id: "categories", label: "Catégories" },
  { id: "articles", label: "Articles" },
  { id: "users", label: "Utilisateurs" },
  { id: "moderation", label: "Modération" },
];

/** Proposé seulement là où DEMO_DATA_ENABLED est activé (dev et uat). */
const DEMO_TAB: { id: Tab; label: string } = { id: "demo", label: "Données de démo" };

const STATUS_LABELS: Record<AdminArticleStatus, string> = {
  PendingReview: "En cours de contrôle",
  Published: "En ligne",
  Rejected: "Rejeté",
  Sold: "Vendu",
  Removed: "Retiré",
};

const buttonClass: string =
  "btn-quiet btn-small";

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-4 panel">
      <h2 className="subtitle">{title}</h2>
      {children}
    </section>
  );
}

export default function AdminPage() {
  const { t }: I18n = useI18n();
  const { auth, loading, getToken } = useAuth();
  const router = useRouter();
  const [tab, setTab] = useState<Tab>("categories");
  const [demoEnabled, setDemoEnabled] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const isAdmin: boolean = auth?.roles?.includes("Admin") ?? false;

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  useEffect(() => {
    if (!isAdmin) return;
    isDemoDataEnabled()
      .then(setDemoEnabled)
      .catch(() => setDemoEnabled(false));
  }, [isAdmin]);

  // getToken change de référence à chaque rendu du contexte : le garder dans une ref rend `run`
  // stable, sinon chaque panneau rechargerait ses données en boucle (useEffect dépend de `run`).
  const getTokenRef = useRef(getToken);
  useEffect(() => {
    getTokenRef.current = getToken;
  }, [getToken]);

  /** Exécute une action du back-office et affiche son erreur éventuelle. */
  const run = useCallback(async (action: (token: string) => Promise<void>): Promise<void> => {
    setError(null);
    try {
      await action(await getTokenRef.current());
    } catch (err) {
      setError(err instanceof Error ? err.message : "Action impossible.");
    }
  }, []);

  if (loading || !auth) return <p className="text-sm text-muted">{t("Chargement…")}</p>;
  if (!isAdmin) {
    return (
      <div role="alert" className="alert">
        {t("Accès réservé aux administrateurs.")}
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-6">
      <h1 className="title">{t("Back-office")}</h1>

      <div role="tablist" aria-label={t("Sections du back-office")} className="flex flex-wrap gap-2">
        {(demoEnabled ? [...TABS, DEMO_TAB] : TABS).map((item: { id: Tab; label: string }) => (
          <button
            key={item.id}
            role="tab"
            id={`tab-${item.id}`}
            aria-selected={tab === item.id}
            aria-controls={`panel-${item.id}`}
            onClick={() => setTab(item.id)}
            className="chip"
          >
            {t(item.label)}
          </button>
        ))}
      </div>

      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}

      <div role="tabpanel" id={`panel-${tab}`} aria-labelledby={`tab-${tab}`}>
        {tab === "categories" && <CategoriesPanel run={run} />}
        {tab === "articles" && <ArticlesPanel run={run} />}
        {tab === "users" && <UsersPanel run={run} currentUserId={auth.userId} />}
        {tab === "moderation" && <ModerationPanel run={run} />}
        {/* Gardé monté : changer d'onglet ne doit pas faire perdre l'avancement. */}
        {demoEnabled && (
          <div hidden={tab !== "demo"} className="space-y-6">
            <DemoDataPanel />
            <DataResetPanel />
          </div>
        )}
      </div>
    </div>
  );
}

type Run = (action: (token: string) => Promise<void>) => Promise<void>;

/**
 * Action destructive d'un panneau : demande confirmation, bloque les doubles clics (une action à la
 * fois par panneau) et expose l'identifiant en cours pour désactiver le bouton concerné.
 */
function usePanelAction(run: Run): { busyId: string | null; act: (id: string, confirmation: string, action: (token: string) => Promise<void>) => Promise<void> } {
  const [busyId, setBusyId] = useState<string | null>(null);
  const act = useCallback(
    async (id: string, confirmation: string, action: (token: string) => Promise<void>): Promise<void> => {
      if (busyId !== null || !window.confirm(confirmation)) return;
      setBusyId(id);
      try {
        await run(action);
      } finally {
        setBusyId(null);
      }
    },
    [busyId, run],
  );
  return { busyId, act };
}

function CategoriesPanel({ run }: { run: Run }) {
  const { t }: I18n = useI18n();
  const [categories, setCategories] = useState<Category[]>([]);
  const [name, setName] = useState<string>("");
  const { busyId, act } = usePanelAction(run);

  const reload = useCallback(() => run(async () => setCategories(await listCategories())), [run]);
  useEffect(() => {
    void reload();
  }, [reload]);

  async function handleCreate(event: FormEvent): Promise<void> {
    event.preventDefault();
    await run(async (token) => {
      await createCategory(token, name.trim());
      setName("");
      setCategories(await listCategories());
    });
  }

  return (
    <Section title={t("Catégories")}>
      <form onSubmit={handleCreate} className="flex flex-wrap items-end gap-2">
        <label className="label">
          {t("Nouvelle catégorie")}
          <input
            value={name}
            onChange={(e) => setName(e.target.value)}
            required
            maxLength={64}
            className="field"
          />
        </label>
        <button type="submit" className={buttonClass}>
          {t("Créer")}
        </button>
      </form>
      <ul className="flex flex-col divide-y divide-line">
        {categories.map((c) => (
          <li key={c.id} className="flex items-center justify-between py-2 text-sm">
            <span>{c.name}</span>
            <button
              className={buttonClass}
              aria-label={t("Supprimer la catégorie {0}", c.name)}
              disabled={busyId !== null}
              onClick={() =>
                act(c.id, t("Supprimer la catégorie « {0} » ?", c.name), async (token) => {
                  await deleteCategory(token, c.id);
                  setCategories(await listCategories());
                })
              }
            >
              {t("Supprimer")}
            </button>
          </li>
        ))}
      </ul>
    </Section>
  );
}

function ArticlesPanel({ run }: { run: Run }) {
  const { t }: I18n = useI18n();
  const [articles, setArticles] = useState<AdminArticle[]>([]);
  const [status, setStatus] = useState<AdminArticleStatus | "">("");
  const { busyId, act } = usePanelAction(run);

  useEffect(() => {
    // Changer vite de filtre peut faire arriver une ancienne réponse après la nouvelle : on l'ignore.
    let cancelled: boolean = false;
    void run(async (token) => {
      const list: AdminArticle[] = await listAdminArticles(token, status || undefined);
      if (!cancelled) setArticles(list);
    });
    return () => {
      cancelled = true;
    };
  }, [run, status]);

  return (
    <Section title={t("Articles")}>
      <label className="flex w-fit flex-col gap-1 text-sm">
        {t("Statut")}
        <select
          value={status}
          onChange={(e) => setStatus(e.target.value as AdminArticleStatus | "")}
          className="field"
        >
          <option value="">{t("Tous")}</option>
          {(Object.keys(STATUS_LABELS) as AdminArticleStatus[]).map((s) => (
            <option key={s} value={s}>
              {t(STATUS_LABELS[s])}
            </option>
          ))}
        </select>
      </label>
      <div className="overflow-x-auto">
      <table className="w-full min-w-xl text-left text-sm">
        <thead>
          <tr className="text-muted">
            <th scope="col" className="py-2">{t("Article")}</th>
            <th scope="col">{t("Vendeur")}</th>
            <th scope="col">{t("Prix")}</th>
            <th scope="col">{t("Statut")}</th>
            <th scope="col"><span className="sr-only">{t("Actions")}</span></th>
          </tr>
        </thead>
        <tbody>
          {articles.map((a) => (
            <tr key={a.id} className="border-t border-line">
              <td className="py-2">{a.title}</td>
              <td>{a.shopName}</td>
              <td>{a.price.toFixed(2)} €</td>
              <td>{t(STATUS_LABELS[a.status])}</td>
              <td className="text-right">
                {(a.status === "Published" || a.status === "PendingReview" || a.status === "Rejected") && (
                  <button
                    className={buttonClass}
                    aria-label={t("Retirer l'article {0}", a.title)}
                    disabled={busyId !== null}
                    onClick={() =>
                      act(a.id, t("Retirer « {0} » de la vente ? Une commande en attente sera annulée.", a.title), async (token) => {
                        await removeArticle(token, a.id);
                        setArticles(await listAdminArticles(token, status || undefined));
                      })
                    }
                  >
                    {t("Retirer")}
                  </button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      </div>
    </Section>
  );
}

function UsersPanel({ run, currentUserId }: { run: Run; currentUserId: string }) {
  const { t }: I18n = useI18n();
  const [users, setUsers] = useState<AdminUser[]>([]);
  const { busyId, act } = usePanelAction(run);

  const reload = useCallback(() => run(async (token) => setUsers(await listUsers(token))), [run]);
  useEffect(() => {
    void reload();
  }, [reload]);

  async function toggle(user: AdminUser): Promise<void> {
    const confirmation: string = user.isSuspended
      ? t("Réactiver {0} ? Ses articles retirés ne sont pas remis en vente.", user.displayName)
      : t("Suspendre {0} ? Ses articles en vente seront retirés et ses commandes en attente annulées.", user.displayName);
    await act(user.id, confirmation, async (token) => {
      if (user.isSuspended) await reactivateUser(token, user.id);
      else await suspendUser(token, user.id);
      setUsers(await listUsers(token));
    });
  }

  return (
    <Section title={t("Utilisateurs")}>
      <p className="text-sm text-muted">
        {t("Suspendre un compte bloque sa connexion et retire définitivement ses articles en vente : une réactivation ne les remet pas en ligne, le vendeur doit les republier (nouvelle modération). La personne est déconnectée du site en moins d'une minute. Les comptes admin ne peuvent pas être suspendus.")}
      </p>
      <div className="overflow-x-auto">
      <table className="w-full min-w-xl text-left text-sm">
        <thead>
          <tr className="text-muted">
            <th scope="col" className="py-2">{t("Utilisateur")}</th>
            <th scope="col">{t("Rôles")}</th>
            <th scope="col">{t("État")}</th>
            <th scope="col"><span className="sr-only">{t("Actions")}</span></th>
          </tr>
        </thead>
        <tbody>
          {users.map((u) => (
            <tr key={u.id} className="border-t border-line">
              <td className="py-2">
                {u.displayName}
                <span className="block text-xs text-muted">{u.email}</span>
              </td>
              <td>{u.roles.join(", ")}</td>
              <td>{u.isSuspended ? t("Suspendu") : t("Actif")}</td>
              <td className="text-right">
                {!u.roles.includes("Admin") && u.id !== currentUserId && (
                  <button
                    className={buttonClass}
                    aria-label={`${u.isSuspended ? t("Réactiver") : t("Suspendre")} ${u.displayName}`}
                    disabled={busyId !== null}
                    onClick={() => toggle(u)}
                  >
                    {u.isSuspended ? t("Réactiver") : t("Suspendre")}
                  </button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      </div>
    </Section>
  );
}

function ModerationPanel({ run }: Readonly<{ run: Run }>) {
  const { busyId, act } = usePanelAction(run);
  return (
    <div className="flex flex-col gap-6">
      <ArticleReviewPanel run={run} busyId={busyId} act={act} />
      <ChatPanel run={run} />
    </div>
  );
}

function ChatPanel({ run }: { run: Run }) {
  const { t, locale }: I18n = useI18n();
  const [messages, setMessages] = useState<AdminChatMessage[]>([]);
  const { busyId, act } = usePanelAction(run);

  const reload = useCallback(() => run(async (token) => setMessages(await listRecentMessages(token))), [run]);
  useEffect(() => {
    void reload();
  }, [reload]);

  return (
    <Section title={t("Modération du chat")}>
      <ul className="flex flex-col divide-y divide-line">
        {messages.map((m) => (
          <li key={m.id} className="flex items-start justify-between gap-4 py-2 text-sm">
            <div>
              <p className={m.deletedAt ? "text-muted line-through" : undefined}>{translateMessage(t, m.content)}</p>
              <p className="text-xs text-muted">
                {m.conversationId}{t(", le")}{" "}{new Date(m.sentAt).toLocaleString(locale)}
              </p>
            </div>
            {!m.deletedAt && (
              <button
                className={buttonClass}
                aria-label={t("Supprimer ce message")}
                disabled={busyId !== null}
                onClick={() =>
                  act(m.id, t("Supprimer ce message ? Les participants verront « message supprimé par la modération »."), async (token) => {
                    await deleteMessage(token, m.id);
                    setMessages(await listRecentMessages(token));
                  })
                }
              >
                {t("Supprimer")}
              </button>
            )}
          </li>
        ))}
      </ul>
    </Section>
  );
}
