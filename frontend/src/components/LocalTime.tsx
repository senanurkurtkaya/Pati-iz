"use client";

import { useSyncExternalStore } from "react";
import { formatLocalDateTime } from "@/lib/format";

const subscribe = () => () => {};

/**
 * UTC zamanı kullanıcının yerel saat diliminde gösterir. Sunucu (UTC) ile tarayıcı saat dilimi
 * farklı olabileceğinden metin yalnız istemcide üretilir; sunucuda ISO değer görünür.
 */
export function LocalTime({ value }: { value: string }) {
  const text = useSyncExternalStore(
    subscribe,
    () => formatLocalDateTime(value),
    () => null,
  );
  return (
    <time dateTime={value} suppressHydrationWarning>
      {text ?? "…"}
    </time>
  );
}
