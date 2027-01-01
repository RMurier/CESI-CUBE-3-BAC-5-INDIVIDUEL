"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { NotificationPreferences } from "@/components/NotificationPreferences";
import { useAuth } from "@/lib/auth-context";
import {
  listNotifications,
  listSubscriptions,
  markRead,
  subscribe,
  unsubscribe,
  type Subscription,
  type UserNotification,
} from "@/lib/api/notification";
import { useI18n, type I18n } from "@/lib/i18n";

const DATE_FORMAT: Intl.DateTimeFormatOptions = { dateStyle: "medium", timeStyle: "short" };

export default function NotificationsPage() {
  const { t, locale }: I18n = useI18n();
  const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, DATE_FORMAT);
  const { auth, loading, getToken } = useAuth();
  const router = useRouter();

  const [notifications, setNotifications] = useState<UserNotification[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  const [subscriptions, setSubscriptions] = useState<Subscription[]>([]);
  const [keyword, setKeyword] = useState("");
  const [subscribing, setSubscribing] = useState(false);
  const [subscribeMessage, setSubscribeMessage] = useState<string | null>(null);

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

  const refresh = useCallback(() => {
    if (!auth) return;
    getToken()
      .then((token: string) => listNotifications(token, auth.userId))
      .then(setNotifications)
      .catch((err: Error) => setError(err.message));
    getToken()
      .then(listSubscriptions)
      .then(setSubscriptions)
      .catch((err: Error) => setSubscribeMessage(err.message));
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [auth]);

  useEffect(() => {
    refresh();
  }, [refresh]);

  if (loading || !auth) return <p className="text-sm text-muted">{t("Chargement…")}</p>;

  async function handleSubscribe(event: FormEvent) {
    event.preventDefault();
    setSubscribeMessage(null);
    setSubscribing(true);
    try {
      await subscribe(await getToken(), keyword);
      setSubscribeMessage(t("Abonnement créé pour « {0} ».", keyword));
      setKeyword("");
      refresh();
    } catch (err) {
      setSubscribeMessage(err instanceof Error ? err.message : "Impossible de créer l'abonnement.");
    } finally {
      setSubscribing(false);
    }
  }

  async function handleUnsubscribe(subscription: Subscription): Promise<void> {
    try {
      await unsubscribe(await getToken(), subscription.id);
      setSubscriptions((all: Subscription[]) => all.filter((s: Subscription) => s.id !== subscription.id));
      setSubscribeMessage(t("« {0} » retiré.", subscription.keyword));
    } catch (err) {
      setSubscribeMessage(err instanceof Error ? err.message : "Impossible de supprimer ce centre d'intérêt.");
    }
  }

  async function handleMarkRead(id: string) {
    try {
      await markRead(await getToken(), id);
      refresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Impossible de marquer comme lue.");
    }
  }

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-10">
      <div>
        <h1 className="title">{t("Notifications")}</h1>
        <p className="mt-2 text-sm text-muted">
          {t("Choisissez vos centres d'intérêt : vous êtes prévenu quand un article correspond, et le catalogue vous en propose.")}
        </p>
      </div>

      <section className="flex flex-col gap-3 panel">
        <h2 className="subtitle">{t("S'abonner à un centre d'intérêt")}</h2>
        <form onSubmit={handleSubscribe} className="flex flex-wrap items-end gap-3">
          <label className="label">
            {t("Mot-clé")}{" "}
            <input
              required
              placeholder={t("ex: figurine")}
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
              className="field"
            />
          </label>
          <button
            type="submit"
            disabled={subscribing}
            className="btn"
          >
            {subscribing ? t("Enregistrement…") : t("S'abonner")}
          </button>
        </form>
        {subscribeMessage && (
          <p role="status" className="text-sm text-muted">
            {t(subscribeMessage)}
          </p>
        )}
        {subscriptions.length > 0 && (
          <ul aria-label={t("Mes centres d'intérêt")} className="flex flex-wrap gap-2">
            {subscriptions.map((subscription: Subscription) => (
              <li key={subscription.id} className="flex items-center gap-2 rounded-full border border-line py-1 pr-1 pl-4 text-sm">
                {subscription.keyword}
                <button
                  type="button"
                  onClick={() => handleUnsubscribe(subscription)}
                  aria-label={t("Retirer {0}", subscription.keyword)}
                  className="flex size-8 items-center justify-center rounded-full hover:bg-line"
                >
                  <span aria-hidden="true">×</span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>

      <NotificationPreferences key={auth.userId} />

      <section className="flex flex-col gap-3">
        <h2 className="subtitle">{t("Mes notifications")}</h2>
        {error && <p className="alert">{t(error)}</p>}
        {notifications !== null && notifications.length === 0 && (
          <p className="text-sm text-muted">{t("Aucune notification pour l'instant.")}</p>
        )}
        {notifications !== null && notifications.length > 0 && (
          <ul className="flex flex-col gap-2">
            {notifications.map((notification) => (
              <li
                key={notification.id}
                className={`row flex items-center justify-between gap-4 ${
                  notification.read ? "text-muted" : "border-brand font-medium"
                }`}
              >
                <div>
                  {notification.link ? (
                    <Link
                      href={notification.link}
                      onClick={() => !notification.read && void handleMarkRead(notification.id)}
                      className="text-sm hover:underline"
                    >
                      {t(notification.message)}
                    </Link>
                  ) : (
                    <p className="text-sm">{t(notification.message)}</p>
                  )}
                  <p className="text-xs text-muted">{dateFormat.format(new Date(notification.createdAt))}</p>
                </div>
                {!notification.read && (
                  <button
                    onClick={() => handleMarkRead(notification.id)}
                    className="btn-quiet btn-small shrink-0"
                  >
                    {t("Marquer comme lue")}
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
