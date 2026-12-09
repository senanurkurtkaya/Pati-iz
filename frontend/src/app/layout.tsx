import type { Metadata, Viewport } from "next";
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
  themeColor: "#d97706",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="tr" className="h-full antialiased">
      <body className="flex min-h-full flex-col bg-stone-50 text-stone-900">
        <AuthProvider>
          <SiteHeader />
          <main className="mx-auto w-full max-w-3xl flex-1 px-4 py-6">{children}</main>
          <footer className="border-t border-stone-200 py-4 text-center text-xs text-stone-500">
            Pati İz · Harita verisi © OpenStreetMap katkıda bulunanlar
          </footer>
        </AuthProvider>
      </body>
    </html>
  );
}
