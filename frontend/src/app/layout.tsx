import type { Metadata, Viewport } from "next";
import "@fontsource-variable/plus-jakarta-sans";
import { SiteFooter } from "@/components/SiteFooter";
import { SiteHeader } from "@/components/SiteHeader";
import { AuthProvider } from "@/features/auth/AuthProvider";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: "Pati İz — Kayıp evcil hayvan arama", template: "%s · Pati İz" },
  description: "Kaybolan kedi ve köpekler için ilan açın, bağlantıyı paylaşın, görenlerden hesap gerektirmeden ihbar alın.",
};

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  themeColor: "#b45309",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="tr" className="h-full antialiased">
      <body className="flex min-h-full flex-col bg-canvas text-stone-900">
        <AuthProvider>
          <a
            href="#icerik"
            className="sr-only focus:not-sr-only focus:fixed focus:left-3 focus:top-3 focus:z-50 focus:rounded-xl focus:bg-white focus:px-4 focus:py-2 focus:font-semibold focus:text-stone-900 focus:shadow-lift focus:ring-2 focus:ring-amber-700"
          >
            İçeriğe geç
          </a>
          <SiteHeader />
          <main id="icerik" tabIndex={-1} className="mx-auto w-full max-w-6xl flex-1 px-4 py-8 focus:outline-none sm:px-6 sm:py-10">
            {children}
          </main>
          <SiteFooter />
        </AuthProvider>
      </body>
    </html>
  );
}
