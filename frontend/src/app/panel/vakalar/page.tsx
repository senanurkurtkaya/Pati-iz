import type { Metadata } from "next";
import { CaseList } from "@/features/cases/CaseList";

export const metadata: Metadata = { title: "Vakalarım" };

export default function MyCasesPage() {
  return <CaseList />;
}
