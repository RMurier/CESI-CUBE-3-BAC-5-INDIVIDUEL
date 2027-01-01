import type { ReactNode } from "react";

/** Connexion et inscription : le formulaire seul, centré. */
export function AuthShell({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <div className="mx-auto flex w-full max-w-md flex-col gap-6 rounded-2xl border border-line p-6 sm:my-8 sm:p-8">
      <h1 className="title">{title}</h1>
      {children}
    </div>
  );
}
