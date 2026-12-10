"use client";

import { useEffect } from "react";
import { apiFetch } from "@/lib/api";

const DAY_MS = 24 * 60 * 60 * 1000;

/**
 * İlan sayfası açıldığında görüntülenme sayacını artırır. Aynı tarayıcıdan 24 saat içinde tekrar sayılmaz
 * (localStorage; kişisel veri değil, yalnız ilan kodu ve zaman). Görünür bir arayüzü yoktur.
 */
export function ViewTracker({ publicId }: { publicId: string }) {
  useEffect(() => {
    const key = `patiiz.viewed.${publicId}`;
    try {
      const last = Number(window.localStorage.getItem(key) ?? 0);
      if (Date.now() - last < DAY_MS) return;
      window.localStorage.setItem(key, String(Date.now()));
    } catch {
      // Depolama kapalı (gizli mod vb.): yine de say; hız sınırı tekrarları sınırlar.
    }
    apiFetch<void>(`/api/public/cases/${publicId}/views`, { method: "POST" }).catch(() => {
      // Sayaç kritik değil: hata kullanıcıya gösterilmez.
    });
  }, [publicId]);
  return null;
}
