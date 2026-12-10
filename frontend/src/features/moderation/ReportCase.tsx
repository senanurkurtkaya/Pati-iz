"use client";

import { useId, useState } from "react";
import { Alert, Button, Field, TextArea } from "@/components/ui";
import { ApiError, postJson } from "@/lib/api";
import type { ReportReason } from "@/lib/types";

const REASONS: Array<{ value: ReportReason; label: string }> = [
  { value: "Fake", label: "Sahte veya dolandırıcılık amaçlı" },
  { value: "Inappropriate", label: "Uygunsuz içerik ya da fotoğraf" },
  { value: "AlreadyFound", label: "Hayvan bulunmuş, ilan hâlâ açık" },
  { value: "Duplicate", label: "Aynı hayvan için mükerrer ilan" },
  { value: "Other", label: "Diğer" },
];

/** Ziyaretçinin ilanı moderatörlere bildirmesi. Hesap gerekmez; bildirenin kimliği saklanmaz. */
export function ReportCase({ publicId }: { publicId: string }) {
  const id = useId();
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState<ReportReason | "">("");
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [sent, setSent] = useState(false);

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!reason) {
      setError("Bir bildirim nedeni seçin.");
      return;
    }
    if (reason === "Other" && !note.trim()) {
      setError("'Diğer' nedeni için kısa bir açıklama yazın.");
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await postJson(`/api/public/cases/${publicId}/reports`, { reason, note: note.trim() || null });
      setSent(true);
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "Bildirim gönderilemedi. Lütfen tekrar deneyin.");
    } finally {
      setBusy(false);
    }
  }

  if (sent) return <Alert tone="success">Teşekkürler. Bildiriminiz moderatörlerimize iletildi.</Alert>;

  if (!open) {
    return (
      <button type="button" onClick={() => setOpen(true)} aria-expanded={false}
        className="self-start rounded text-sm font-medium text-stone-700 underline underline-offset-2 hover:text-red-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800">
        Bu ilanı bildir
      </button>
    );
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-3" aria-labelledby={`${id}-title`} noValidate>
      <h2 id={`${id}-title`} className="text-base font-semibold text-stone-900">İlanı moderatörlere bildir</h2>
      <fieldset className="flex flex-col gap-2">
        <legend className="mb-1 text-sm font-medium text-stone-800">Neden bildiriyorsunuz?</legend>
        {REASONS.map((r) => (
          <label key={r.value} className="flex min-h-11 cursor-pointer items-center gap-3 rounded-xl px-2 text-sm text-stone-800 hover:bg-stone-50">
            <input type="radio" name={`${id}-reason`} value={r.value} checked={reason === r.value}
              onChange={() => setReason(r.value)} className="size-5 accent-amber-700" />
            {r.label}
          </label>
        ))}
      </fieldset>
      <Field label={reason === "Other" ? "Açıklama (zorunlu)" : "Açıklama (isteğe bağlı)"} htmlFor={`${id}-note`}
        hint="Kişisel bilgi yazmayın. En fazla 500 karakter.">
        <TextArea id={`${id}-note`} value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} />
      </Field>
      {error && <Alert>{error}</Alert>}
      <div className="flex gap-2">
        <Button type="submit" busy={busy}>Bildir</Button>
        <Button type="button" variant="ghost" onClick={() => { setOpen(false); setError(null); }}>Vazgeç</Button>
      </div>
    </form>
  );
}
