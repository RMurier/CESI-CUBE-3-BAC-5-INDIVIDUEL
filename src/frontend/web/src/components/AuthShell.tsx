import Image from "next/image";
import type { ReactNode } from "react";

/** Connexion et inscription : le formulaire à côté d'un grand aplat de marque. */
export function AuthShell({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <div className="mx-auto grid w-full max-w-5xl overflow-hidden rounded-3xl bg-surface md:grid-cols-2">
      <div className="hidden items-center justify-center bg-sun p-10 md:flex">
        <Image
          unoptimized
          src="/demo/photos/gameboy-3.jpg"
          alt=""
          width={742}
          height={900}
          className="max-h-96 w-auto -rotate-6 mix-blend-multiply"
        />
      </div>
      <div className="flex flex-col gap-6 p-6 sm:p-10">
        <h1 className="title">{title}</h1>
        {children}
      </div>
    </div>
  );
}
