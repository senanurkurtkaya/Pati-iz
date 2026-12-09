"use client";

import { useRouter } from "next/navigation";
import { useEffect, type ReactNode } from "react";
import { Spinner } from "@/components/ui";
import { useAuth } from "./AuthProvider";

/**
 * Panel sayfalarında oturum yoksa girişe yönlendirir. Bu yalnız kullanıcı deneyimi içindir;
 * yetki kontrolü her istekte API'de yapılır.
 */
export function RequireAuth({ children }: { children: ReactNode }) {
  const { state } = useAuth();
  const router = useRouter();

  useEffect(() => {
    if (state.status === "anonymous") {
      const next = window.location.pathname + window.location.search;
      router.replace(`/giris?next=${encodeURIComponent(next)}`);
    }
  }, [state.status, router]);

  if (state.status !== "authenticated") {
    return (
      <div className="flex items-center justify-center gap-2 py-16 text-stone-500" role="status">
        <Spinner /> Oturum kontrol ediliyor…
      </div>
    );
  }
  return <>{children}</>;
}
