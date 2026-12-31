"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from "react";
import { getConversation, markConversationRead, sendMessage, type ChatMessage, type Conversation } from "@/lib/api/chat";
import { useAuth } from "@/lib/auth-context";
import { useChatUpdates } from "@/lib/use-chat-updates";

const MAX_LENGTH: number = 1000;
const dateFormat: Intl.DateTimeFormat = new Intl.DateTimeFormat("fr-FR", { dateStyle: "short", timeStyle: "short" });

function Bubble({ message, mine, otherName }: Readonly<{ message: ChatMessage; mine: boolean; otherName: string }>) {
  return (
    <li className={`flex max-w-[80%] flex-col gap-1 ${mine ? "self-end items-end" : "self-start items-start"}`}>
      <span className="sr-only">{mine ? "Vous" : otherName} :</span>
      <p
        className={`whitespace-pre-wrap rounded-2xl px-4 py-2 [overflow-wrap:anywhere] ${
          mine ? "rounded-br-sm bg-brand text-on-brand" : "rounded-bl-sm bg-surface"
        } ${message.isDeleted ? "italic" : ""}`}
      >
        {message.content}
      </p>
      <time dateTime={message.sentAt} className="text-xs text-muted">
        {dateFormat.format(new Date(message.sentAt))}
      </time>
    </li>
  );
}

export function ConversationClient({ id }: Readonly<{ id: string }>) {
  const { auth, loading, getToken }: ReturnType<typeof useAuth> = useAuth();
  const router: ReturnType<typeof useRouter> = useRouter();
  const [conversation, setConversation] = useState<Conversation | null>(null);
  const [draft, setDraft] = useState<string>("");
  const [sending, setSending] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [sendError, setSendError] = useState<string | null>(null);
  const endRef = useRef<HTMLDivElement>(null);
  const readUpTo = useRef<string | null>(null);
  const latestRequest = useRef<number>(0);

  useEffect(() => {
    if (!loading && !auth) router.push("/login");
  }, [loading, auth, router]);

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
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Link href="/messages" className="link w-fit text-sm">
        Tous mes messages
      </Link>
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
      {!conversation && !error && <p className="text-sm text-muted">Chargement…</p>}
      {conversation && auth && (
        <>
          <div className="border-b-2 border-line pb-4">
            <h1 className="title">{conversation.otherName}</h1>
            <Link href={`/articles/${conversation.articleId}`} className="link text-sm">
              {conversation.articleTitle}
            </Link>
          </div>
          {conversation.messages.length === 0 && (
            <p className="text-sm text-muted">Posez votre question sur cet article.</p>
          )}
          <ul aria-label="Messages" aria-live="polite" className="flex flex-col gap-4">
            {conversation.messages.map((message: ChatMessage) => (
              <Bubble key={message.id} message={message} mine={message.senderId === auth.userId} otherName={conversation.otherName} />
            ))}
          </ul>
          <form onSubmit={handleSubmit} aria-label="Écrire un message" className="flex flex-col gap-2">
            <label className="label">
              Votre message{" "}
              <textarea
                required
                rows={3}
                maxLength={MAX_LENGTH}
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
                onKeyDown={handleKeyDown}
                className="field"
              />
            </label>
            {sendError && (
              <p role="alert" className="alert">
                {sendError}
              </p>
            )}
            <button
              type="submit"
              disabled={sending || draft.trim() === ""}
              className="btn"
            >
              {sending ? "Envoi…" : "Envoyer"}
            </button>
            <p className="text-xs text-muted">
              Pour votre sécurité, payez toujours sur le site : les emails et numéros de téléphone sont masqués.
            </p>
          </form>
          <div ref={endRef} />
        </>
      )}
    </div>
  );
}
