"use client";

import { useEffect, type ReactNode } from "react";
import { Spinner } from "@/components/ui";
import { loginUrl } from "@/lib/auth";
import { useAuth } from "./AuthProvider";

/**
 * Panel sayfalarında oturum yoksa Keycloak girişine gönderir (tam sayfa). Bu yalnız kullanıcı deneyimi
 * içindir; yetki kontrolü her istekte API'de yapılır.
 */
export function RequireAuth({ children }: { children: ReactNode }) {
  const { state } = useAuth();

  useEffect(() => {
    if (state.status === "anonymous") {
      window.location.assign(loginUrl(window.location.pathname + window.location.search));
    }
  }, [state.status]);

  if (state.status !== "authenticated") {
    return (
      <div className="flex items-center justify-center gap-2 py-16 text-stone-600" role="status">
        <Spinner /> {state.status === "anonymous" ? "Giriş sayfasına yönlendiriliyorsunuz…" : "Oturum kontrol ediliyor…"}
      </div>
    );
  }
  return <>{children}</>;
}
