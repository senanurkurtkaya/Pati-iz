import { cx } from "@/components/ui";
import { caseStatusLabel, sightingStatusLabel } from "@/lib/format";
import type { CaseStatus, SightingStatus } from "@/lib/types";

const caseTone: Record<CaseStatus, string> = {
  Open: "bg-amber-100 text-amber-900",
  Found: "bg-emerald-100 text-emerald-900",
  Closed: "bg-stone-200 text-stone-700",
  Archived: "bg-stone-200 text-stone-700",
  Removed: "bg-red-100 text-red-900",
};

const sightingTone: Record<SightingStatus, string> = {
  Pending: "bg-sky-100 text-sky-900",
  Relevant: "bg-emerald-100 text-emerald-900",
  Dismissed: "bg-stone-200 text-stone-600",
};

export function CaseStatusBadge({ status }: { status: CaseStatus }) {
  return (
    <span className={cx("rounded-full px-2.5 py-1 text-xs font-semibold", caseTone[status])}>
      {caseStatusLabel[status]}
    </span>
  );
}

export function SightingStatusBadge({ status }: { status: SightingStatus }) {
  return (
    <span className={cx("rounded-full px-2.5 py-1 text-xs font-semibold", sightingTone[status])}>
      {sightingStatusLabel[status]}
    </span>
  );
}
