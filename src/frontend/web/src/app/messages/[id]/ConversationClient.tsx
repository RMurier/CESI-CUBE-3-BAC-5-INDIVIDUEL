"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from "react";
import { ArticlePhotoImage } from "@/components/ArticlePhotoImage";
import { OrderProgress } from "@/components/OrderProgress";
import { RateOrder } from "@/components/RateOrder";
import { OrderStepPanel } from "@/components/OrderStepPanel";
import { OfferPanel } from "@/components/OfferPanel";
import { ArticleStatus, getArticle, type Article } from "@/lib/api/catalog";
import { getConversation, markConversationRead, sendMessage, type ChatMessage, type Conversation } from "@/lib/api/chat";
import { getOrder, orderStatusLabel, type Order } from "@/lib/api/orders";
import { useAuth } from "@/lib/auth-context";
import { useChatUpdates } from "@/lib/use-chat-updates";
import { useI18n, type I18n } from "@/lib/i18n";
import { translateName } from "@/lib/i18n/translate";

const MAX_LENGTH: number = 1000;
const CURRENCY: Intl.NumberFormatOptions = { style: "currency", currency: "EUR" };
const DATE_FORMAT: Intl.DateTimeFormatOptions = { dateStyle: "short", timeStyle: "short" };

/** Étape de la livraison ou offre de prix, au milieu du fil. */
function StepLine({ message, author }: Readonly<{ message: ChatMessage; author: string }>) {
  const { t, locale }: I18n = useI18n();
  const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, DATE_FORMAT);
  return (
    <li className="flex flex-col items-center gap-0.5 border-y border-line py-3 text-center">
      {message.orderStep === "Offer" && <p className="text-xs text-muted">{author}</p>}
      <p className="font-semibold">{t(message.content)}</p>
      <time dateTime={message.sentAt} className="text-xs text-muted">
        {dateFormat.format(new Date(message.sentAt))}
      </time>
    </li>
  );
}

/** L'article de la conversation, null tant qu'il charge ou s'il n'est plus consultable. */
function useArticle(conversation: Conversation | null): Article | null {
  const [article, setArticle] = useState<Article | null>(null);
  const articleId: string | undefined = conversation?.articleId;

  useEffect(() => {
    if (!articleId) return;
    let active: boolean = true;
    getArticle(articleId)
      .then((loaded: Article) => active && setArticle(loaded))
      // Une coupure passagère ne doit pas faire disparaître l'article déjà affiché, ni l'offre en cours de saisie.
      .catch(() => active && setArticle((shown: Article | null) => (shown?.id === articleId ? shown : null)));
    return () => {
      active = false;
    };
  }, [articleId, conversation]); // relu avec le fil : l'article peut être vendu entre-temps

  return article;
}

/** L'article dont on parle et, s'il est acheté, où en est la livraison et quoi faire. */
function Summary({
  conversation,
  article,
  userId,
}: Readonly<{ conversation: Conversation; article: Article | null; userId: string }>) {
  const { t, locale }: I18n = useI18n();
  const currency: Intl.NumberFormat = new Intl.NumberFormat(locale, CURRENCY);
  const { getToken }: ReturnType<typeof useAuth> = useAuth();
  const [order, setOrder] = useState<Order | null>(null);
  const { articleId, articleTitle, orderId, orderStep, sellerId }: Conversation = conversation;
  const isSeller: boolean = sellerId === userId;

  useEffect(() => {
    if (!orderId) return;
    let active: boolean = true;
    getToken()
      .then((token: string) => getOrder(token, orderId))
      .then((loaded: Order) => active && setOrder(loaded))
      .catch(() => undefined); // les étapes restent lisibles dans le fil
    return () => {
      active = false;
    };
    // getToken change à chaque rendu du provider : volontairement hors des dépendances.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [orderId, orderStep, conversation]);

  return (
    <div className="flex flex-col gap-4 border-b border-line pb-5">
      <div className="flex items-center gap-4">
        {article && article.photos.length > 0 && (
          <div className="stage size-16 shrink-0">
            <ArticlePhotoImage article={article} photo={article.photos[0]} alt="" className="h-full w-full object-cover" />
          </div>
        )}
        <div className="min-w-0">
          <h1 className="subtitle">{translateName(t, conversation.otherName)}</h1>
          {!isSeller && (
            <Link href={`/vendeurs/${sellerId}`} className="link block w-fit text-sm">
              {t("Voir le vendeur et ses avis")}
            </Link>
          )}
          {article ? (
            <>
              <Link href={`/articles/${articleId}`} className="link text-sm">
                {articleTitle}
              </Link>
              <p className="text-sm text-muted">{currency.format(article.price)}</p>
            </>
          ) : (
            <p className="text-sm text-muted">{articleTitle}</p>
          )}
        </div>
      </div>
      {orderId && (
        <section aria-label={t("Livraison")} className="flex flex-col gap-4">
          {order && (
            <>
              <OrderProgress status={order.status} />
              <p className="sr-only">{t(orderStatusLabel[order.status])}</p>
              <OrderStepPanel order={order} isSeller={order.sellerId === userId} onChange={setOrder} />
              <RateOrder order={order} isSeller={order.sellerId === userId} />
            </>
          )}
          <Link href={`/commandes/${orderId}`} className="link w-fit text-sm">
            {t("Voir la commande")}
          </Link>
        </section>
      )}
    </div>
  );
}

function Bubble({ message, mine, otherName }: Readonly<{ message: ChatMessage; mine: boolean; otherName: string }>) {
  const { t, locale }: I18n = useI18n();
  const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat(locale, DATE_FORMAT);
  return (
    <li className={`flex max-w-[80%] flex-col gap-1 ${mine ? "self-end items-end" : "self-start items-start"}`}>
      <span className="sr-only">{mine ? t("Vous") : translateName(t, otherName)} :</span>
      <p
        className={`whitespace-pre-wrap rounded-2xl px-4 py-2 [overflow-wrap:anywhere] ${
          mine ? "rounded-br-sm bg-brand text-on-brand" : "rounded-bl-sm bg-surface"
        } ${message.isDeleted ? "italic" : ""}`}
      >
        {message.isDeleted ? t(message.content) : message.content}
      </p>
      <time dateTime={message.sentAt} className="text-xs text-muted">
        {dateFormat.format(new Date(message.sentAt))}
      </time>
    </li>
  );
}

export function ConversationClient({ id }: Readonly<{ id: string }>) {
  const { t }: I18n = useI18n();
  const { auth, getToken }: ReturnType<typeof useAuth> = useAuth();
  const [conversation, setConversation] = useState<Conversation | null>(null);
  const article: Article | null = useArticle(conversation);
  const [draft, setDraft] = useState<string>("");
  const [sending, setSending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [sendError, setSendError] = useState<string | null>(null);
  const endRef = useRef<HTMLDivElement>(null);
  const readUpTo = useRef<string | null>(null);
  const latestRequest = useRef<number>(0);

  const refresh = useCallback(
    async (token: string): Promise<void> => {
      const request: number = ++latestRequest.current;
      try {
        const loaded: Conversation = await getConversation(token, id);
        // Une réponse plus ancienne ne doit pas effacer un message arrivé depuis.
        if (request !== latestRequest.current) return;
        setConversation(loaded);
        setError(null);
        const last: string | undefined = loaded.messages.at(-1)?.id;
        if (last && last !== readUpTo.current) {
          await markConversationRead(token, id, last);
          readUpTo.current = last;
        }
      } catch (err) {
        setError(err instanceof Error ? err.message : "Conversation introuvable.");
      }
    },
    [id],
  );
  useChatUpdates(refresh);

  const lastMessageId: string | undefined = conversation?.messages.at(-1)?.id;
  useEffect(() => {
    if (lastMessageId) endRef.current?.scrollIntoView?.({ block: "nearest" });
  }, [lastMessageId]);

  async function submit(): Promise<void> {
    if (sending || draft.trim() === "") return;
    setSendError(null);
    setSending(true);
    try {
      const token: string = await getToken();
      await sendMessage(token, id, draft);
      // Garder ce qui a été tapé pendant l'envoi.
      setDraft((typed: string) => (typed === draft ? "" : typed));
      await refresh(token);
    } catch (err) {
      setSendError(err instanceof Error ? err.message : "Votre message n'a pas été envoyé.");
    } finally {
      setSending(false);
    }
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>): void {
    event.preventDefault();
    void submit();
  }

  function handleKeyDown(event: KeyboardEvent<HTMLTextAreaElement>): void {
    if (event.key !== "Enter" || event.shiftKey || event.nativeEvent.isComposing) return;
    event.preventDefault();
    void submit();
  }

  return (
    <div className="flex w-full max-w-3xl flex-col gap-6">
      <Link href="/messages" className="link w-fit text-sm lg:hidden">
        {t("Tous mes messages")}
      </Link>
      {error && (
        <p role="alert" className="alert">
          {t(error)}
        </p>
      )}
      {!conversation && !error && <p className="text-sm text-muted">{t("Chargement…")}</p>}
      {conversation && auth && (
        <>
          <Summary conversation={conversation} article={article} userId={auth.userId} />
          {conversation.messages.length === 0 && (
            <p className="text-sm text-muted">{t("Posez votre question sur cet article.")}</p>
          )}
          <ul aria-label={t("Messages")} aria-live="polite" className="flex flex-col gap-4">
            {conversation.messages.map((message: ChatMessage) =>
              message.orderStep && !message.isDeleted ? (
                <StepLine key={message.id} message={message} author={message.senderId === auth.userId ? t("Vous") : translateName(t, conversation.otherName)} />
              ) : (
                <Bubble key={message.id} message={message} mine={message.senderId === auth.userId} otherName={conversation.otherName} />
              ),
            )}
          </ul>
          {!conversation.orderId && article?.status === ArticleStatus.Published && (
            <OfferPanel article={article} conversation={conversation} isSeller={conversation.sellerId === auth.userId} />
          )}
          <form onSubmit={handleSubmit} aria-label={t("Écrire un message")} className="flex flex-col gap-2">
            <label className="label">
              {t("Votre message")}{" "}
              <textarea
                required
                rows={2}
                maxLength={MAX_LENGTH}
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
                onKeyDown={handleKeyDown}
                className="field"
              />
            </label>
            {sendError && (
              <p role="alert" className="alert">
                {t(sendError)}
              </p>
            )}
            <button
              type="submit"
              disabled={sending || draft.trim() === ""}
              className="btn"
            >
              {sending ? t("Envoi…") : t("Envoyer")}
            </button>
            <p className="text-xs text-muted">
              {t("Pour votre sécurité, payez toujours sur le site : les emails et numéros de téléphone sont masqués.")}
            </p>
          </form>
          <div ref={endRef} />
        </>
      )}
    </div>
  );
}
