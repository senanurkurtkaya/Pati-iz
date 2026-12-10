"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { apiFetch, postJson, resetCsrfToken } from "@/lib/api";
import type { CurrentUser, LogoutResponse } from "@/lib/types";

type AuthState =
  | { status: "loading"; user: null }
  | { status: "anonymous"; user: null }
  | { status: "authenticated"; user: CurrentUser };

interface AuthContextValue {
  state: AuthState;
  /** Uygulama oturumunu kapatır ve Keycloak oturumunu da kapatmak için oraya gider. */
  logout: () => Promise<void>;
  /** Son 5 dakikada giriş yapılmamışsa API 403 `reauthentication_required` döner (çağıran yönetir). */
  deleteAccount: () => Promise<void>;
  refresh: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

/** Oturum HttpOnly çerezde; istemci yalnız /api/auth/me sonucunu bilir. */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<AuthState>({ status: "loading", user: null });

  const refresh = useCallback(async () => {
    try {
      const user = await apiFetch<CurrentUser>("/api/auth/me");
      setState({ status: "authenticated", user });
    } catch {
      setState({ status: "anonymous", user: null });
    }
  }, []);

  useEffect(() => {
    // İlk yüklemede oturum durumunu öğren (harici sistemle senkronizasyon).
    // eslint-disable-next-line react-hooks/set-state-in-effect
    void refresh();
  }, [refresh]);

  const value = useMemo<AuthContextValue>(
    () => ({
      state,
      refresh,
      async logout() {
        let logoutUrl = "/";
        try {
          logoutUrl = (await postJson<LogoutResponse>("/api/auth/logout", {})).logoutUrl;
        } catch {
          // Uygulama oturumu kapatılamadıysa yine de ana sayfaya dön; /api/auth/me durumu gösterir.
        }
        resetCsrfToken();
        setState({ status: "anonymous", user: null });
        window.location.assign(logoutUrl);
      },
      async deleteAccount() {
        await postJson<void>("/api/auth/account/delete", {});
        resetCsrfToken();
        // Durum burada değiştirilmez: çağıran tam sayfa yükleme yapar (panel yönlendirmesiyle yarış olmasın).
      },
    }),
    [state, refresh],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth, AuthProvider içinde kullanılmalı.");
  return ctx;
}
