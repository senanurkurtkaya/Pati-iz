import type { Metadata } from "next";
import { NewCaseForm } from "@/features/cases/NewCaseForm";

export const metadata: Metadata = { title: "Yeni kayıp ilanı" };

export default function NewCasePage() {
  return <NewCaseForm />;
}
