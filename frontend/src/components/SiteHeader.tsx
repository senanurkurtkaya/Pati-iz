"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useAuth } from "@/features/auth/AuthProvider";

export function SiteHeader() {
  const { state, logout } = useAuth();
  const router = useRouter();

  return (
    <header className="border-b border-stone-200 bg-white/90 backdrop-blur">
      <div className="mx-auto flex max-w-3xl items-center justify-between gap-3 px-4 py-3">
        <Link href="/" className="flex items-center gap-2 text-lg font-extrabold tracking-tight text-stone-900">
          <span aria-hidden className="text-2xl">🐾</span> Pati İz
        </Link>
        <nav className="flex items-center gap-1 text-sm" aria-label="Ana menü">
          {state.status === "authenticated" ? (
            <>
              <Link href="/panel/vakalar" className="rounded-lg px-3 py-2 font-medium text-stone-700 hover:bg-stone-100">
                Vakalarım
              </Link>
              <button
                type="button"
                className="rounded-lg px-3 py-2 font-medium text-stone-700 hover:bg-stone-100"
                onClick={async () => {
                  await logout().catch(() => undefined);
                  router.push("/");
                }}
              >
                Çıkış
              </button>
            </>
          ) : state.status === "anonymous" ? (
            <>
              <Link href="/giris" className="rounded-lg px-3 py-2 font-medium text-stone-700 hover:bg-stone-100">
                Giriş
              </Link>
              <Link href="/kayit" className="rounded-lg bg-amber-600 px-3 py-2 font-semibold text-white hover:bg-amber-700">
                Kayıt ol
              </Link>
            </>
          ) : null}
        </nav>
      </div>
    </header>
  );
}
