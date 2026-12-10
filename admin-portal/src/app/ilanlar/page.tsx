import { Suspense } from "react";
import { Loading } from "@/components/ui";
import { CaseTable } from "./CaseTable";

export default function CasesPage() {
  return (
    <Suspense fallback={<Loading />}>
      <CaseTable />
    </Suspense>
  );
}
