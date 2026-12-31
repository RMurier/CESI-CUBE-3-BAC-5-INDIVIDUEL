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
          mine ? "bg-foreground text-background" : "bg-black/[.06] dark:bg-white/[.12]"
        } ${message.isDeleted ? "italic" : ""}`}
      >
        {message.content}
      </p>
      <time dateTime={message.sentAt} className="text-xs text-zinc-600 dark:text-zinc-400">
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
    <div className="flex flex-col gap-6">
      <Link href="/messages" className="w-fit text-sm underline">
        Tous mes messages
      </Link>
      {error && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          {error}
        </p>
      )}
      {!conversation && !error && <p className="text-sm text-zinc-500">Chargement…</p>}
      {conversation && auth && (
        <>
          <div>
            <h1 className="text-2xl font-semibold tracking-tight">{conversation.otherName}</h1>
            <Link href={`/articles/${conversation.articleId}`} className="text-sm underline">
              {conversation.articleTitle}
            </Link>
          </div>
          {conversation.messages.length === 0 && (
            <p className="text-sm text-zinc-600 dark:text-zinc-400">Posez votre question sur cet article.</p>
          )}
          <ul aria-label="Messages" aria-live="polite" className="flex flex-col gap-4">
            {conversation.messages.map((message: ChatMessage) => (
              <Bubble key={message.id} message={message} mine={message.senderId === auth.userId} otherName={conversation.otherName} />
            ))}
          </ul>
          <form onSubmit={handleSubmit} aria-label="Écrire un message" className="flex flex-col gap-2">
            <label className="flex flex-col gap-1 text-sm">
              Votre message{" "}
              <textarea
                required
                rows={3}
                maxLength={MAX_LENGTH}
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
                onKeyDown={handleKeyDown}
                className="rounded-lg border border-black/[.08] bg-transparent px-3 py-2 dark:border-white/[.145]"
              />
            </label>
            {sendError && (
              <p role="alert" className="text-sm text-red-600 dark:text-red-400">
                {sendError}
              </p>
            )}
            <button
              type="submit"
              disabled={sending || draft.trim() === ""}
              className="w-fit rounded-full bg-foreground px-5 py-2 text-background disabled:opacity-50"
            >
              {sending ? "Envoi…" : "Envoyer"}
            </button>
            <p className="text-xs text-zinc-600 dark:text-zinc-400">
              Pour votre sécurité, payez toujours sur le site : les emails et numéros de téléphone sont masqués.
            </p>
          </form>
          <div ref={endRef} />
        </>
      )}
    </div>
  );
}
