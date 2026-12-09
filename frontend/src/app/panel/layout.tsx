import type { Metadata } from "next";
import { RequireAuth } from "@/features/auth/RequireAuth";

export const metadata: Metadata = {
  title: "Panel",
  robots: { index: false, follow: false },
};

export default function PanelLayout({ children }: LayoutProps<"/panel">) {
  return <RequireAuth>{children}</RequireAuth>;
}
