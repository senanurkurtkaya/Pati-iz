import type { Metadata } from "next";
import { RequireAuth } from "@/features/auth/RequireAuth";

export const metadata: Metadata = {
  title: "Panel",
  robots: { index: false, follow: false },
};

/** Panel sayfaları okunabilir bir genişlikte (formlar ve vaka ayrıntısı). */
export default function PanelLayout({ children }: LayoutProps<"/panel">) {
  return (
    <div className="mx-auto w-full max-w-3xl">
      <RequireAuth>{children}</RequireAuth>
    </div>
  );
}
