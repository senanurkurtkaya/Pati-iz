"use client";

import { useState } from "react";
import { Button } from "./ui";

/** Eski tarayıcılar ve güvenli olmayan (HTTP) bağlamlar için geçici metin alanıyla kopyalama. */
function legacyCopy(text: string): boolean {
  const area = document.createElement("textarea");
  area.value = text;
  area.setAttribute("readonly", "");
  area.style.position = "fixed";
  area.style.opacity = "0";
  document.body.appendChild(area);
  area.select();
  area.setSelectionRange(0, text.length);
  let ok = false;
  try {
    ok = document.execCommand("copy");
  } catch {
    ok = false;
  }
  area.remove();
  return ok;
}

/** Bağlantıyı panoya kopyalar; Clipboard API yoksa veya izin verilmezse eski yönteme düşer. */
export function CopyLinkButton({ url, label = "Bağlantıyı kopyala" }: { url: string; label?: string }) {
  const [state, setState] = useState<"idle" | "copied" | "failed">("idle");

  async function copy() {
    let ok = false;
    if (navigator.clipboard?.writeText) {
      try {
        await navigator.clipboard.writeText(url);
        ok = true;
      } catch {
        ok = false;
      }
    }
    if (!ok) ok = legacyCopy(url);

    setState(ok ? "copied" : "failed");
    setTimeout(() => setState("idle"), 2500);
  }

  return (
    <div className="flex flex-col gap-1">
      <Button type="button" variant="secondary" onClick={copy}>
        {state === "copied" ? "Kopyalandı ✓" : label}
      </Button>
      <span aria-live="polite" className="text-xs text-red-700">
        {state === "failed" ? "Kopyalanamadı; bağlantıyı yukarıdaki kutudan seçip kopyalayın." : ""}
      </span>
    </div>
  );
}
