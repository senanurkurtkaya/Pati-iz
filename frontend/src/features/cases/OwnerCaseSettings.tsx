"use client";

import { useState, type FormEvent } from "react";
import { Alert, Button } from "@/components/ui";
import { ApiError, postJson } from "@/lib/api";
import { formatLocalDate } from "@/lib/format";
import type { OwnerCase } from "@/lib/types";
import { ContactFields, contactFieldError, type ContactValue } from "./ContactFields";

const DAY_MS = 24 * 60 * 60 * 1000;
/** Arşive bu kadar gün kala panelde "Hâlâ arıyorum" uyarısı belirir. */
const WARN_DAYS = 30;

/**
 * Arşiv/kaldırma durum bildirimi ve "Hâlâ arıyorum" düğmesi. Açık ilanda arşiv tarihi yaklaşınca, arşivlenmiş
 * ilanda her zaman görünür. Moderatörün kaldırdığı ilanda gerekçe gösterilir.
 */
export function CaseLifecycleNotice({ item, onChange }: { item: OwnerCase; onChange: (c: OwnerCase) => void }) {
  // Sayfa açıldığı anın saati yeterli (uyarı gün ölçeğinde).
  const [openedAt] = useState(() => Date.now());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function confirm() {
    setBusy(true);
    setError(null);
    try {
      onChange(await postJson<OwnerCase>(`/api/cases/${item.id}/confirm`, {}));
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "İşlem yapılamadı. Lütfen tekrar deneyin.");
    } finally {
      setBusy(false);
    }
  }

  if (item.status === "Removed") {
    return (
      <div role="alert" className="rounded-2xl border border-red-300 bg-red-50 p-4 text-sm text-red-900">
        <p className="font-semibold">Bu ilan moderatörlerimiz tarafından yayından kaldırıldı.</p>
        {item.removalReason && <p className="mt-1">Gerekçe: {item.removalReason}</p>}
        <p className="mt-1">Bir hata olduğunu düşünüyorsanız size gönderdiğimiz e-postayı yanıtlayın.</p>
      </div>
    );
  }

  const archived = item.status === "Archived";
  const dueSoon = item.status === "Open" && item.archiveDueAtUtc !== null
    && new Date(item.archiveDueAtUtc).getTime() - openedAt < WARN_DAYS * DAY_MS;
  if (!archived && !dueSoon) return null;

  return (
    <div role="status" className="flex flex-col gap-3 rounded-2xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-950">
      <div>
        <p className="font-semibold">
          {archived ? "İlanınız arşivde." : `İlanınız ${formatLocalDate(item.archiveDueAtUtc!)} tarihinde arşive alınacak.`}
        </p>
        <p className="mt-1">
          {archived
            ? "Uzun süre onaylanmadığı için listeden ve aramadan düştü; ilan ve ihbarlar silinmedi. Hâlâ arıyorsanız tek tıkla yeniden yayına alın."
            : "Hâlâ arıyorsanız aşağıdaki düğmeye basın; ilan 90 gün daha yayında kalır."}
        </p>
      </div>
      {error && <Alert>{error}</Alert>}
      <Button onClick={confirm} busy={busy} className="self-start">
        {archived ? "İlanı yeniden aç" : "Hâlâ arıyorum"}
      </Button>
    </div>
  );
}

/** Açık ilanın görünürlüğü (listede göster) ve herkese açık iletişim bilgisi. */
export function CaseVisibilitySettings({ item, onChange }: { item: OwnerCase; onChange: (c: OwnerCase) => void }) {
  const [listingBusy, setListingBusy] = useState(false);
  const [listingError, setListingError] = useState<string | null>(null);
  const [contact, setContact] = useState<ContactValue>({
    phone: item.contactPhone ?? "",
    email: item.contactEmail ?? "",
    consent: item.contactPhone !== null || item.contactEmail !== null,
  });
  const [contactBusy, setContactBusy] = useState(false);
  const [contactErrors, setContactErrors] = useState<Record<string, string>>({});
  const [contactMessage, setContactMessage] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  async function toggleListing(listed: boolean) {
    setListingBusy(true);
    setListingError(null);
    try {
      onChange(await postJson<OwnerCase>(`/api/cases/${item.id}/listing`, { listedPublicly: listed }, "PATCH"));
    } catch (e) {
      setListingError(e instanceof ApiError ? e.message : "Ayar kaydedilemedi.");
    } finally {
      setListingBusy(false);
    }
  }

  async function saveContact(event: FormEvent) {
    event.preventDefault();
    setContactErrors({});
    setContactMessage(null);
    const hasAny = contact.phone.trim() !== "" || contact.email.trim() !== "";
    if (hasAny && !contact.consent) {
      setContactErrors({ contactconsent: "İletişim bilgilerinizin ilanda gösterilmesi için açık rıza kutusunu işaretleyin." });
      return;
    }
    setContactBusy(true);
    try {
      const updated = await postJson<OwnerCase>(`/api/cases/${item.id}/contact`,
        { phone: contact.phone, email: contact.email, consent: contact.consent }, "PUT");
      onChange(updated);
      setContact({ phone: updated.contactPhone ?? "", email: updated.contactEmail ?? "", consent: hasAny });
      setContactMessage({ tone: "success", text: hasAny ? "İletişim bilgisi kaydedildi." : "İletişim bilgisi ve rızanız silindi." });
    } catch (e) {
      if (e instanceof ApiError) {
        setContactErrors(contactFieldError(e.code, e.message));
        setContactMessage({ tone: "error", text: e.message });
      } else {
        setContactMessage({ tone: "error", text: "Kaydedilemedi. Bağlantınızı kontrol edin." });
      }
    } finally {
      setContactBusy(false);
    }
  }

  return (
    <div className="flex flex-col gap-5">
      <div className="flex items-start justify-between gap-4">
        <div>
          <h3 className="font-semibold text-stone-900">Kayıp ilanları listesinde göster</h3>
          <p className="mt-1 text-sm text-stone-600">
            Kapalıysa ilan listede ve semt aramasında görünmez; bağlantıyla açılmaya ve yakında hayvan gördüğünü
            bildirenlere önerilmeye devam eder.
          </p>
        </div>
        <label className="flex shrink-0 cursor-pointer items-center gap-2 text-sm font-medium text-stone-800">
          <input type="checkbox" role="switch" className="size-5 accent-amber-700" checked={item.listedPublicly}
            disabled={listingBusy} aria-checked={item.listedPublicly}
            onChange={(e) => toggleListing(e.target.checked)} />
          {item.listedPublicly ? "Açık" : "Kapalı"}
          <span className="sr-only"> (kayıp ilanları listesinde göster)</span>
        </label>
      </div>
      {listingError && <p className="text-xs font-medium text-red-700">{listingError}</p>}

      <form onSubmit={saveContact} className="flex flex-col gap-3" noValidate>
        <ContactFields idPrefix="edit-contact" value={contact} onChange={setContact} errors={contactErrors} />
        {contactMessage && <Alert tone={contactMessage.tone}>{contactMessage.text}</Alert>}
        <Button type="submit" variant="secondary" busy={contactBusy} className="self-start">
          İletişim bilgisini kaydet
        </Button>
      </form>
    </div>
  );
}
