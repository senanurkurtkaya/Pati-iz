"use client";

import { useState } from "react";
import { Alert, Button } from "@/components/ui";
import { ApiError, apiFetch } from "@/lib/api";
import type { PublicContact } from "@/lib/types";

/** "+905321234567" → "+90 532 123 45 67" (yalnız Türkiye numaraları biçimlenir). */
function displayPhone(e164: string): string {
  const m = /^\+90(\d{3})(\d{3})(\d{2})(\d{2})$/.exec(e164);
  return m ? `+90 ${m[1]} ${m[2]} ${m[3]} ${m[4]}` : e164;
}

/**
 * Sahibin rızayla paylaştığı iletişim bilgisi sayfaya gömülmez: ziyaretçi düğmeye basınca ayrı uçtan alınır.
 * Bu, numaraların otomatik olarak toplanmasını zorlaştırır.
 */
export function ContactReveal({ publicId, petName }: { publicId: string; petName: string }) {
  const [contact, setContact] = useState<PublicContact | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function reveal() {
    setBusy(true);
    setError(null);
    try {
      setContact(await apiFetch<PublicContact>(`/api/public/cases/${publicId}/contact`));
    } catch (e) {
      setError(
        e instanceof ApiError && e.status === 429
          ? "Kısa sürede çok fazla iletişim bilgisi görüntülendi. Lütfen daha sonra tekrar deneyin."
          : e instanceof ApiError && e.status === 404
            ? "İlan sahibi iletişim bilgisini kaldırmış."
            : "İletişim bilgisi alınamadı. Lütfen tekrar deneyin.",
      );
    } finally {
      setBusy(false);
    }
  }

  if (contact) {
    return (
      <div className="flex flex-col gap-2" aria-live="polite">
        <p className="text-sm text-stone-700">{petName} hakkında bilginiz varsa sahibine doğrudan ulaşabilirsiniz:</p>
        <ul className="flex flex-col gap-2 sm:flex-row">
          {contact.phone && (
            <li>
              <a href={`tel:${contact.phone}`}
                className="inline-flex min-h-11 items-center gap-2 rounded-xl bg-emerald-700 px-4 font-semibold text-white hover:bg-emerald-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-emerald-800">
                <span aria-hidden>📞</span> {displayPhone(contact.phone)}
              </a>
            </li>
          )}
          {contact.email && (
            <li>
              <a href={`mailto:${contact.email}?subject=${encodeURIComponent(`${petName} ilanı hakkında`)}`}
                className="inline-flex min-h-11 items-center gap-2 break-all rounded-xl bg-white px-4 font-semibold text-stone-800 ring-1 ring-stone-400 hover:bg-stone-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800">
                <span aria-hidden>✉️</span> {contact.email}
              </a>
            </li>
          )}
        </ul>
        <p className="text-xs text-stone-600">
          Bu bilgiyi yalnız {petName} hakkında haber vermek için kullanın. Sahibinden para veya ödül talep eden
          mesajlara karşı dikkatli olun.
        </p>
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-2">
      <Button type="button" variant="secondary" busy={busy} onClick={reveal} className="self-start">
        İletişim bilgisini göster
      </Button>
      {error && <Alert>{error}</Alert>}
    </div>
  );
}
