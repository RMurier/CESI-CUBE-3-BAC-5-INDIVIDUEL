import type { Metadata } from "next";
import { Archivo } from "next/font/google";
import "./globals.css";
import { AuthProvider } from "@/lib/auth-context";
import { ClientErrorReporter } from "@/components/ClientErrorReporter";
import { Footer } from "@/components/Footer";
import { NavBar } from "@/components/NavBar";

// Une seule police, à largeur variable : large pour les titres, normale pour le texte.
const archivo = Archivo({
  variable: "--font-archivo",
  subsets: ["latin"],
  axes: ["wdth"],
});

export const metadata: Metadata = {
  title: "Collector.shop",
  description: "Marketplace d'objets de collection entre particuliers",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html
      lang="fr"
      className={`${archivo.variable} h-full antialiased`}
    >
      <body className="min-h-full flex flex-col">
        <ClientErrorReporter />
        <AuthProvider>
          <NavBar />
          <main className="mx-auto flex w-full max-w-7xl flex-1 flex-col px-4 py-8 sm:px-6 sm:py-10">{children}</main>
          <Footer />
        </AuthProvider>
      </body>
    </html>
  );
}
