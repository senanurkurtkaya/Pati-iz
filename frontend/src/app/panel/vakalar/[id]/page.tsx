import type { Metadata } from "next";
import { CaseDetail } from "@/features/cases/CaseDetail";

export const metadata: Metadata = { title: "İlan ayrıntısı" };

export default function CaseDetailPage() {
  return <CaseDetail />;
}
