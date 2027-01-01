import type { Metadata } from "next";
import { Archivo } from "next/font/google";
import "./globals.css";
import { AuthProvider } from "@/lib/auth-context";
import { ClientErrorReporter } from "@/components/ClientErrorReporter";
import { Footer } from "@/components/Footer";
import { NavBar } from "@/components/NavBar";
import { I18nProvider } from "@/lib/i18n";
import type { Language } from "@/lib/i18n/language";
import { requestLanguage } from "@/lib/i18n/server";
import { translate } from "@/lib/i18n/translate";

const archivo = Archivo({
  variable: "--font-archivo",
  subsets: ["latin"],
});

export async function generateMetadata(): Promise<Metadata> {
  return { title: "Collector.shop", description: translate(await requestLanguage(), "Marketplace d'objets de collection entre particuliers") };
}

export default async function RootLayout({ children }: LayoutProps<"/">) {
  const language: Language = await requestLanguage();
  return (
    <html
      lang={language}
      className={`${archivo.variable} h-full antialiased`}
    >
      <body className="min-h-full flex flex-col">
        <ClientErrorReporter />
        <I18nProvider language={language}>
          <AuthProvider>
            <NavBar />
            <main className="mx-auto flex w-full max-w-7xl flex-1 flex-col px-4 py-8 sm:px-6 sm:py-10">{children}</main>
            <Footer />
          </AuthProvider>
        </I18nProvider>
      </body>
    </html>
  );
}
