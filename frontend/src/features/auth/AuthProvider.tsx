"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { ApiError, apiFetch, postJson, resetCsrfToken } from "@/lib/api";
import type { CurrentUser } from "@/lib/types";

type AuthState =
  | { status: "loading"; user: null }
  | { status: "anonymous"; user: null }
  | { status: "authenticated"; user: CurrentUser };

interface AuthContextValue {
  state: AuthState;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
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
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) setState({ status: "anonymous", user: null });
      else setState({ status: "anonymous", user: null });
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
      async login(email, password) {
        const user = await postJson<CurrentUser>("/api/auth/login", { email, password });
        resetCsrfToken(); // token kimliğe bağlı
        setState({ status: "authenticated", user });
      },
      async register(email, password) {
        const user = await postJson<CurrentUser>("/api/auth/register", { email, password });
        resetCsrfToken();
        setState({ status: "authenticated", user });
      },
      async logout() {
        await postJson<void>("/api/auth/logout", {});
        resetCsrfToken();
        setState({ status: "anonymous", user: null });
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
