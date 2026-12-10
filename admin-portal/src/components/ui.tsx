import type { ButtonHTMLAttributes, ReactNode } from "react";
import type { CaseStatus } from "@/lib/types";
import { statusLabel } from "@/lib/types";

export function cx(...classes: Array<string | false | null | undefined>): string {
  return classes.filter(Boolean).join(" ");
}

type Variant = "primary" | "secondary" | "danger";
const variants: Record<Variant, string> = {
  primary: "bg-stone-900 text-white hover:bg-stone-700 disabled:bg-stone-400",
  secondary: "bg-white text-stone-900 ring-1 ring-stone-400 hover:bg-stone-50 disabled:text-stone-400",
  danger: "bg-red-700 text-white hover:bg-red-800 disabled:bg-red-300",
};

export function Button({ variant = "primary", busy = false, className, children, disabled, ...props }:
  ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant; busy?: boolean }) {
  return (
    <button {...props} disabled={disabled || busy} aria-busy={busy || undefined}
      className={cx("inline-flex min-h-11 items-center justify-center gap-2 rounded-lg px-4 text-sm font-semibold",
        "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-700 disabled:cursor-not-allowed",
        variants[variant], className)}>
      {busy && <Spinner />}
      {children}
    </button>
  );
}

export function Spinner() {
  return <span aria-hidden className="inline-block size-4 animate-spin rounded-full border-2 border-current border-r-transparent" />;
}

export function Card({ children, className }: { children: ReactNode; className?: string }) {
  return <section className={cx("rounded-xl bg-white p-4 shadow-sm ring-1 ring-stone-200 sm:p-5", className)}>{children}</section>;
}

export function Alert({ tone = "error", children }: { tone?: "error" | "success" | "info"; children: ReactNode }) {
  const styles = {
    error: "border-red-300 bg-red-50 text-red-900",
    success: "border-emerald-300 bg-emerald-50 text-emerald-900",
    info: "border-sky-300 bg-sky-50 text-sky-900",
  }[tone];
  return <div role={tone === "error" ? "alert" : "status"} className={cx("rounded-lg border px-4 py-3 text-sm", styles)}>{children}</div>;
}

const statusTone: Record<CaseStatus, string> = {
  Open: "bg-amber-100 text-amber-950",
  Found: "bg-emerald-100 text-emerald-950",
  Closed: "bg-stone-200 text-stone-800",
  Archived: "bg-stone-200 text-stone-800",
  Removed: "bg-red-100 text-red-900",
};

export function StatusBadge({ status }: { status: CaseStatus }) {
  return <span className={cx("rounded-full px-2.5 py-0.5 text-xs font-semibold", statusTone[status])}>{statusLabel[status]}</span>;
}

export function Loading({ label = "Yükleniyor…" }: { label?: string }) {
  return <div role="status" className="flex items-center gap-2 py-10 text-stone-700"><Spinner /> {label}</div>;
}
