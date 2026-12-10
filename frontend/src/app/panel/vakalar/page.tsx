import type { Metadata } from "next";
import { CaseList } from "@/features/cases/CaseList";

export const metadata: Metadata = { title: "İlanlarım" };

export default function MyCasesPage() {
  return <CaseList />;
}
