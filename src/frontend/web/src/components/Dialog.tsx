"use client";

import { useId, useLayoutEffect, useRef, type ReactNode } from "react";

/** Fenêtre modale : à afficher seulement quand elle est ouverte. Le navigateur gère le focus et la touche Échap. */
export function Dialog({
  title,
  busy,
  onClose,
  children,
}: Readonly<{ title: string; busy: boolean; onClose: () => void; children: ReactNode }>) {
  const ref = useRef<HTMLDialogElement>(null);
  const titleId: string = useId();

  useLayoutEffect(() => {
    const dialog: HTMLDialogElement | null = ref.current;
    dialog?.showModal();
    return () => dialog?.close(); // rend le focus au bouton qui l'a ouverte
  }, []);

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      onCancel={(event) => {
        // Envoi en cours : fermer laisserait croire que rien n'est parti.
        if (busy) event.preventDefault();
      }}
      onClose={() => {
        // L'évènement arrive en différé : l'ignorer si la fenêtre a été rouverte entre-temps.
        if (!ref.current?.open) onClose();
      }}
      className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-line bg-background p-5 text-foreground backdrop:bg-black/60 sm:p-6"
    >
      <h2 id={titleId} className="subtitle mb-4">
        {title}
      </h2>
      {children}
    </dialog>
  );
}
