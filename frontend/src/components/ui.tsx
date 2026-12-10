import Link from "next/link";
import type { ButtonHTMLAttributes, ComponentProps, InputHTMLAttributes, ReactNode, TextareaHTMLAttributes } from "react";
import { cloneElement, isValidElement } from "react";
import { CircleAlert, CircleCheck, Info } from "lucide-react";

export function cx(...classes: Array<string | false | null | undefined>): string {
  return classes.filter(Boolean).join(" ");
}

type ButtonVariant = "primary" | "secondary" | "danger" | "ghost" | "light";
type ButtonSize = "md" | "lg";

const buttonStyles: Record<ButtonVariant, string> = {
  primary:
    "bg-amber-700 text-white shadow-sm shadow-amber-900/20 hover:bg-amber-800 disabled:bg-amber-300 disabled:text-amber-950 disabled:shadow-none",
  secondary: "bg-white text-stone-800 shadow-xs ring-1 ring-stone-400 hover:bg-stone-50 disabled:text-stone-500",
  danger: "bg-white text-red-800 ring-1 ring-red-400 hover:bg-red-50 disabled:text-red-400",
  ghost: "text-stone-700 hover:bg-stone-100",
  light: "bg-white text-amber-900 shadow-sm hover:bg-amber-50",
};

const sizeStyles: Record<ButtonSize, string> = {
  md: "min-h-11 px-4 py-2 text-sm",
  lg: "min-h-12 px-6 py-3 text-base",
};

/** Düğme ve düğme gibi görünen bağlantılar için ortak sınıflar. */
export function buttonClass(variant: ButtonVariant = "primary", size: ButtonSize = "md", className?: string): string {
  return cx(
    "inline-flex items-center justify-center gap-2 rounded-xl font-semibold transition",
    "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800",
    "active:translate-y-px disabled:cursor-not-allowed",
    sizeStyles[size],
    buttonStyles[variant],
    className,
  );
}

export function Button({
  variant = "primary",
  size = "md",
  busy = false,
  className,
  children,
  disabled,
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: ButtonVariant; size?: ButtonSize; busy?: boolean }) {
  return (
    <button
      {...props}
      disabled={disabled || busy}
      aria-busy={busy || undefined}
      className={buttonClass(variant, size, className)}
    >
      {busy && <Spinner />}
      {children}
    </button>
  );
}

/** Uygulama içi gezinme için düğme görünümlü bağlantı. */
export function ButtonLink({
  variant = "primary",
  size = "md",
  className,
  ...props
}: ComponentProps<typeof Link> & { variant?: ButtonVariant; size?: ButtonSize }) {
  return <Link {...props} className={buttonClass(variant, size, className)} />;
}

export function Spinner() {
  return (
    <span
      aria-hidden
      className="inline-block size-4 animate-spin rounded-full border-2 border-current border-r-transparent"
    />
  );
}

/** Ortalanmış yükleniyor göstergesi. */
export function Loading({ label = "Yükleniyor…" }: { label?: string }) {
  return (
    <div className="flex items-center justify-center gap-2 py-16 text-stone-600" role="status">
      <Spinner /> {label}
    </div>
  );
}

/** Sayfa başlığı: küçük üst etiket, başlık, açıklama ve sağda eylemler. */
export function PageHeader({
  eyebrow,
  title,
  description,
  actions,
}: {
  eyebrow?: string;
  title: ReactNode;
  description?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <header className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
      <div className="max-w-2xl">
        {eyebrow && <p className="text-sm font-semibold text-amber-800">{eyebrow}</p>}
        <h1 className="mt-1 text-3xl font-extrabold tracking-tight text-stone-900 sm:text-4xl">{title}</h1>
        {description && <div className="mt-2 text-base text-stone-600">{description}</div>}
      </div>
      {actions && <div className="flex shrink-0 flex-wrap gap-2">{actions}</div>}
    </header>
  );
}

/** Boş liste / sonuç yok durumu. */
export function EmptyState({
  icon,
  title,
  children,
  action,
}: {
  icon: ReactNode;
  title: string;
  children?: ReactNode;
  action?: ReactNode;
}) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-3xl border border-dashed border-stone-300 bg-white/60 px-6 py-12 text-center">
      <span aria-hidden className="flex size-14 items-center justify-center rounded-2xl bg-amber-100 text-amber-800">
        {icon}
      </span>
      <h2 className="text-lg font-bold text-stone-900">{title}</h2>
      {children && <div className="max-w-md text-sm text-stone-600">{children}</div>}
      {action && <div className="mt-2">{action}</div>}
    </div>
  );
}

export function Field({
  label,
  htmlFor,
  hint,
  error,
  children,
}: {
  label: string;
  htmlFor: string;
  hint?: string;
  error?: string;
  children: ReactNode;
}) {
  // Ekran okuyucular hata/ipucu metnini alanla birlikte okusun diye alanı bu metinlere bağlar.
  const describedBy = error ? `${htmlFor}-error` : hint ? `${htmlFor}-hint` : undefined;
  const control = isValidElement<{ "aria-invalid"?: boolean; "aria-describedby"?: string }>(children)
    ? cloneElement(children, {
        "aria-invalid": error ? true : children.props["aria-invalid"],
        "aria-describedby": [children.props["aria-describedby"], describedBy].filter(Boolean).join(" ") || undefined,
      })
    : children;
  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={htmlFor} className="text-sm font-semibold text-stone-800">
        {label}
      </label>
      {control}
      {hint && !error && <p id={`${htmlFor}-hint`} className="text-xs text-stone-600">{hint}</p>}
      {error && (
        <p id={`${htmlFor}-error`} className="flex items-center gap-1 text-xs font-medium text-red-800">
          <CircleAlert aria-hidden className="size-3.5 shrink-0" />
          {error}
        </p>
      )}
    </div>
  );
}

const inputBase =
  "w-full rounded-xl border border-stone-500 bg-white px-3.5 py-2.5 text-base text-stone-900 shadow-xs transition " +
  "placeholder:text-stone-500 hover:border-stone-600 focus:border-amber-700 focus:outline-none focus:ring-4 focus:ring-amber-600/25 " +
  "aria-[invalid=true]:border-red-600 aria-[invalid=true]:focus:ring-red-600/20";

export function TextInput(props: InputHTMLAttributes<HTMLInputElement>) {
  return <input {...props} className={cx(inputBase, props.className)} />;
}

export function TextArea(props: TextareaHTMLAttributes<HTMLTextAreaElement>) {
  return <textarea rows={3} {...props} className={cx(inputBase, props.className)} />;
}

export function Alert({ tone = "error", children }: { tone?: "error" | "success" | "info"; children: ReactNode }) {
  const styles = {
    error: "border-red-200 bg-red-50 text-red-900",
    success: "border-emerald-200 bg-emerald-50 text-emerald-900",
    info: "border-sky-200 bg-sky-50 text-sky-900",
  }[tone];
  const Icon = tone === "error" ? CircleAlert : tone === "success" ? CircleCheck : Info;
  return (
    <div role={tone === "error" ? "alert" : "status"} className={cx("flex gap-3 rounded-2xl border px-4 py-3 text-sm", styles)}>
      <Icon aria-hidden className="mt-0.5 size-4 shrink-0" />
      <div className="min-w-0 flex-1">{children}</div>
    </div>
  );
}

export function Card({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <section className={cx("rounded-3xl bg-white p-5 shadow-card ring-1 ring-stone-200/80 sm:p-7", className)}>
      {children}
    </section>
  );
}

/** Doğrulama hatasından sonra odağı ilk hatalı alana taşır (WCAG 3.3.1); yoksa hata özetine. */
export function focusFirstInvalid(form: HTMLFormElement | null) {
  if (!form) return;
  // React tıklama/gönderim olaylarındaki güncellemeyi olay bitince işler; bir sonraki görevde DOM günceldir.
  setTimeout(() => {
    const target =
      form.querySelector<HTMLElement>('[aria-invalid="true"]') ??
      form.querySelector<HTMLElement>('[data-invalid="true"] button, [data-invalid="true"] input') ??
      form.querySelector<HTMLElement>('[role="alert"]');
    if (!target) return;
    if (target.getAttribute("role") === "alert") target.tabIndex = -1;
    target.focus();
  }, 0);
}

/** Uzun formları numaralı bölümlere ayırır (ilan açma). */
export function FormSection({ step, title, description, children }: { step: number; title: string; description?: string; children: ReactNode }) {
  const headingId = `form-section-${step}`;
  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-5 border-t border-stone-200 pt-7 first:border-t-0 first:pt-0">
      <div className="flex items-start gap-3">
        <span aria-hidden className="flex size-8 shrink-0 items-center justify-center rounded-full bg-amber-700 text-sm font-bold text-white">
          {step}
        </span>
        <div>
          <h2 id={headingId} className="text-lg font-bold text-stone-900">{title}</h2>
          {description && <p className="text-sm text-stone-600">{description}</p>}
        </div>
      </div>
      <div className="flex flex-col gap-5 sm:pl-11">{children}</div>
    </section>
  );
}
