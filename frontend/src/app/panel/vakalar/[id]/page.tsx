import type { Metadata } from "next";
import { CaseDetail } from "@/features/cases/CaseDetail";

export const metadata: Metadata = { title: "Vaka" };

export default function CaseDetailPage() {
  return <CaseDetail />;
}
