"use client";

import { useSyncExternalStore } from "react";
import { Alert } from "@/components/ui";

const subscribe = () => () => {};

/** Hesap silindikten sonra ana sayfada gösterilen onay. */
export function AccountDeletedNotice() {
  const deleted = useSyncExternalStore(
    subscribe,
    () => new URLSearchParams(window.location.search).has("hesap-silindi"),
    () => false,
  );
  if (!deleted) return null;
  return <Alert tone="success">Hesabınız ve tüm verileriniz silindi.</Alert>;
}
