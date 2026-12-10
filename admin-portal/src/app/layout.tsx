import type { Metadata } from "next";
import { AuthGate } from "@/components/AuthGate";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: "Pati İz Yönetim", template: "%s · Pati İz Yönetim" },
  robots: { index: false, follow: false },
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="tr" className="h-full antialiased">
      <body className="flex min-h-full flex-col bg-stone-100 text-stone-900">
        <AuthGate>{children}</AuthGate>
      </body>
    </html>
  );
}
