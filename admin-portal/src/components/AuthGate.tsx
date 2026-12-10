"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from "react";
import { ApiError, apiFetch, postJson } from "@/lib/api";
import type { CurrentUser } from "@/lib/types";
import { Alert, Button, Card, Loading, cx } from "./ui";

const ModeratorContext = createContext<CurrentUser | null>(null);
export const useModerator = () => useContext(ModeratorContext);

const NAV = [
  { href: "/", label: "Özet" },
  { href: "/bildirimler", label: "Bildirimler" },
  { href: "/ilanlar", label: "İlanlar" },
];

/**
 * Portalın tamamı moderatör oturumu ister. Oturum yoksa giriş kartı gösterilir; giriş Keycloak'ın
 * 'pati-iz-admin-portal' istemcisiyle yapılır ve yalnız 'moderator' rolü olan hesaplar kabul edilir.
 */
export function AuthGate({ children }: { children: ReactNode }) {
  const pathname = usePathname();
  const [user, setUser] = useState<CurrentUser | null | undefined>(undefined);
  const [loginError, setLoginError] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setUser(await apiFetch<CurrentUser>("/api/admin/auth/me"));
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) setUser(null);
      else setError("Sunucuya ulaşılamadı. Sayfayı yenileyin.");
    }
  }, []);

  useEffect(() => {
    const reason = new URLSearchParams(window.location.search).get("hata");
    // eslint-disable-next-line react-hooks/set-state-in-effect -- adres çubuğundaki giriş hatası bir kez okunur
    if (reason === "yetki") setLoginError("Bu hesabın moderatör yetkisi yok. Yetkili bir hesapla giriş yapın.");
    else if (reason === "giris") setLoginError("Giriş tamamlanamadı. Lütfen tekrar deneyin.");
    void load();
  }, [load]);

  async function logout() {
    try {
      const { logoutUrl } = await postJson<{ logoutUrl: string }>("/api/admin/auth/logout");
      window.location.assign(logoutUrl);
    } catch {
      window.location.reload(); // yerel oturum yine de kapandı
    }
  }

  if (error) return <main className="mx-auto max-w-md p-6"><Alert>{error}</Alert></main>;
  if (user === undefined) return <main className="mx-auto max-w-md p-6"><Loading label="Oturum denetleniyor…" /></main>;

  if (user === null) {
    const returnUrl = encodeURIComponent(pathname || "/");
    return (
      <main className="mx-auto flex min-h-full max-w-md flex-col justify-center gap-4 p-6">
        <Card>
          <h1 className="text-xl font-bold text-stone-900">Pati İz Yönetim</h1>
          <p className="mt-2 text-sm text-stone-700">
            Bu portal yalnız moderatörler içindir. İlan bildirimlerini inceler, gerektiğinde ilanları yayından kaldırırsınız.
          </p>
          {loginError && <div className="mt-4"><Alert>{loginError}</Alert></div>}
          <a href={`/api/admin/auth/login?returnUrl=${returnUrl}`}
            className="mt-5 inline-flex min-h-11 w-full items-center justify-center rounded-lg bg-stone-900 px-4 text-sm font-semibold text-white hover:bg-stone-700 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-700">
            Moderatör olarak giriş yap
          </a>
        </Card>
      </main>
    );
  }

  return (
    <ModeratorContext.Provider value={user}>
      <a href="#icerik" className="sr-only focus:not-sr-only focus:absolute focus:left-2 focus:top-2 focus:z-10 focus:rounded focus:bg-white focus:px-3 focus:py-2">
        İçeriğe geç
      </a>
      <header className="border-b border-stone-300 bg-white">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center justify-between gap-3 px-4 py-3">
          <Link href="/" className="font-bold text-stone-900">🐾 Pati İz Yönetim</Link>
          <nav aria-label="Ana menü">
            <ul className="flex flex-wrap gap-1">
              {NAV.map((item) => {
                const active = item.href === "/" ? pathname === "/" : pathname.startsWith(item.href);
                return (
                  <li key={item.href}>
                    <Link href={item.href} aria-current={active ? "page" : undefined}
                      className={cx("inline-flex min-h-11 items-center rounded-lg px-3 text-sm font-medium",
                        active ? "bg-stone-900 text-white" : "text-stone-800 hover:bg-stone-100")}>
                      {item.label}
                    </Link>
                  </li>
                );
              })}
            </ul>
          </nav>
          <div className="flex items-center gap-2 text-sm text-stone-700">
            <span className="hidden sm:inline">{user.email}</span>
            <Button variant="secondary" onClick={logout}>Çıkış</Button>
          </div>
        </div>
      </header>
      <main id="icerik" className="mx-auto w-full max-w-5xl flex-1 px-4 py-6">{children}</main>
    </ModeratorContext.Provider>
  );
}
