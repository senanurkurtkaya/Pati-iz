"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Suspense, useEffect, useId, useState } from "react";
import { LogOut, Menu, PawPrint, Plus, X } from "lucide-react";
import { buttonClass, cx } from "@/components/ui";
import { useAuth } from "@/features/auth/AuthProvider";
import { loginUrl, registerUrl } from "@/lib/auth";

const linkBase =
  "rounded-xl px-3 py-2 text-sm font-medium transition hover:bg-stone-100 hover:text-stone-900 " +
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800";

type NavLinkProps = { href: string; children: React.ReactNode; onNavigate?: () => void };

/** Etkin sayfa işareti adres çubuğuna bağlı; cacheComponents altında Suspense içinde okunur. */
function NavLink(props: NavLinkProps) {
  return (
    <Suspense fallback={<NavLinkView {...props} active={false} />}>
      <ActiveNavLink {...props} />
    </Suspense>
  );
}

function ActiveNavLink(props: NavLinkProps) {
  const pathname = usePathname();
  const { href } = props;
  const active = pathname === href || (href !== "/" && pathname.startsWith(`${href}/`));
  return <NavLinkView {...props} active={active} />;
}

function NavLinkView({ href, children, onNavigate, active }: NavLinkProps & { active: boolean }) {
  return (
    <Link
      href={href}
      onClick={onNavigate}
      aria-current={active ? "page" : undefined}
      className={cx(linkBase, active ? "bg-amber-50 font-semibold text-amber-900" : "text-stone-700")}
    >
      {children}
    </Link>
  );
}

export function Logo() {
  return (
    <Link
      href="/"
      className="flex items-center gap-2 rounded-xl text-lg font-extrabold tracking-tight text-stone-900 focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-amber-800"
    >
      <span aria-hidden className="flex size-9 items-center justify-center rounded-xl bg-amber-700 text-white shadow-sm shadow-amber-900/30">
        <PawPrint className="size-5" strokeWidth={2.5} />
      </span>
      Pati İz
    </Link>
  );
}

export function SiteHeader() {
  const { state, logout } = useAuth();
  const [open, setOpen] = useState(false);
  const menuId = useId();
  const signedIn = state.status === "authenticated";

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && setOpen(false);
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open]);

  const close = () => setOpen(false);
  const links = (
    <>
      <NavLink href="/kayiplar" onNavigate={close}>Kayıp ilanları</NavLink>
      <NavLink href="/gordum" onNavigate={close}>Bir hayvan gördüm</NavLink>
      {signedIn && (
        <>
          <NavLink href="/panel/vakalar" onNavigate={close}>İlanlarım</NavLink>
          <NavLink href="/panel/hesap" onNavigate={close}>Hesabım</NavLink>
        </>
      )}
    </>
  );

  const account =
    state.status === "authenticated" ? (
      <button type="button" className={cx(linkBase, "inline-flex items-center gap-2 text-stone-700")} onClick={() => logout()}>
        <LogOut aria-hidden className="size-4" /> Çıkış
      </button>
    ) : state.status === "anonymous" ? (
      // Tam sayfa gezinme: akış API ve Keycloak üzerinden geçer.
      <>
        <a href={loginUrl()} className={cx(linkBase, "text-stone-700")}>Giriş</a>
        <a href={registerUrl()} className={cx(linkBase, "text-stone-700")}>Kayıt ol</a>
      </>
    ) : null;

  return (
    <header className="sticky top-0 z-40 border-b border-stone-200/80 bg-white/85 backdrop-blur-md">
      <div className="mx-auto flex h-16 max-w-6xl items-center justify-between gap-3 px-4 sm:px-6">
        <Logo />

        <nav aria-label="Ana menü" className="hidden items-center gap-1 lg:flex">
          {links}
        </nav>

        <div className="flex items-center gap-2">
          <div className="hidden items-center gap-1 lg:flex">{account}</div>
          <Link href="/panel/vakalar/yeni" className={buttonClass("primary", "md", "max-sm:hidden")}>
            <Plus aria-hidden className="size-4" strokeWidth={2.5} /> İlan aç
          </Link>
          <button
            type="button"
            aria-expanded={open}
            aria-controls={menuId}
            onClick={() => setOpen((v) => !v)}
            className="inline-flex size-11 items-center justify-center rounded-xl text-stone-800 ring-1 ring-stone-300 hover:bg-stone-100 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800 lg:hidden"
          >
            {open ? <X aria-hidden className="size-5" /> : <Menu aria-hidden className="size-5" />}
            <span className="sr-only">{open ? "Menüyü kapat" : "Menüyü aç"}</span>
          </button>
        </div>
      </div>

      <div id={menuId} hidden={!open} className="border-t border-stone-200 bg-white lg:hidden">
        <nav aria-label="Mobil menü" className="mx-auto flex max-w-6xl flex-col gap-1 px-4 py-3 sm:px-6">
          <Link href="/panel/vakalar/yeni" onClick={close} className={buttonClass("primary", "lg", "mb-2 sm:hidden")}>
            <Plus aria-hidden className="size-5" strokeWidth={2.5} /> Kayıp ilanı aç
          </Link>
          {links}
          <div className="mt-2 flex flex-wrap gap-1 border-t border-stone-200 pt-2">{account}</div>
        </nav>
      </div>
    </header>
  );
}
