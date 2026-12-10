"use client";

import Link from "next/link";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Alert, Button, Card, Loading, StatusBadge } from "@/components/ui";
import { ApiError, apiFetch, postJson } from "@/lib/api";
import { formatCount, formatDateTime, reasonLabel, speciesLabel, type CaseDetail } from "@/lib/types";

const REASON_TEMPLATES = [
  "İlan sahte veya dolandırıcılık amaçlı görünüyor.",
  "İlanda uygunsuz içerik ya da fotoğraf var.",
  "Aynı hayvan için mükerrer ilan.",
];

export function CaseReview({ id, siteUrl }: { id: string; siteUrl: string }) {
  const [item, setItem] = useState<CaseDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reason, setReason] = useState("");
  const [reasonError, setReasonError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setItem(await apiFetch<CaseDetail>(`/api/admin/cases/${id}`));
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "İlan yüklenemedi.");
    }
  }, [id]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- ilk yükleme
    void load();
  }, [load]);

  async function remove(event: FormEvent) {
    event.preventDefault();
    if (!reason.trim()) {
      setReasonError("Kaldırma gerekçesi zorunlu; ilan sahibine e-postayla gönderilir.");
      return;
    }
    if (!window.confirm("İlan yayından kaldırılacak ve sahibine gerekçeyle e-posta gönderilecek. Onaylıyor musunuz?")) return;
    setBusy(true);
    setReasonError(null);
    setMessage(null);
    try {
      setItem(await postJson<CaseDetail>(`/api/admin/cases/${id}/remove`, { reason: reason.trim() }));
      setReason("");
      setMessage("İlan yayından kaldırıldı.");
    } catch (e) {
      if (e instanceof ApiError) setReasonError(e.fieldErrors.reason ?? e.message);
      else setReasonError("İşlem yapılamadı.");
    } finally {
      setBusy(false);
    }
  }

  async function restore() {
    if (!window.confirm("İlan yeniden yayına alınacak. Onaylıyor musunuz?")) return;
    setBusy(true);
    setMessage(null);
    try {
      setItem(await postJson<CaseDetail>(`/api/admin/cases/${id}/restore`));
      setMessage("İlan yeniden yayında.");
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "İşlem yapılamadı.");
    } finally {
      setBusy(false);
    }
  }

  if (error) return <Alert>{error} <Link href="/ilanlar" className="font-semibold underline">İlanlara dön</Link></Alert>;
  if (!item) return <Loading />;
  const c = item.summary;
  const removable = c.status !== "Removed";

  return (
    <div className="flex flex-col gap-4">
      <Link href="/ilanlar" className="self-start text-sm font-medium text-stone-800 underline underline-offset-2">← İlanlar</Link>
      {message && <Alert tone="success">{message}</Alert>}

      <Card>
        <div className="flex flex-col gap-4 sm:flex-row">
          {c.photoUrl ? (
            // eslint-disable-next-line @next/next/no-img-element -- moderatör fotoğraf ucu, API'den akıtılır
            <img src={c.photoUrl} alt={`${c.petName} ilan fotoğrafı`} className="w-full max-w-xs rounded-lg bg-stone-100 object-contain sm:w-56" />
          ) : (
            <div className="flex size-40 items-center justify-center rounded-lg bg-stone-100 text-sm text-stone-700">Fotoğraf yok</div>
          )}
          <div className="min-w-0 flex-1">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="text-2xl font-bold text-stone-900">{c.petName}</h1>
              <StatusBadge status={c.status} />
            </div>
            <dl className="mt-3 grid grid-cols-1 gap-x-6 gap-y-2 text-sm sm:grid-cols-2">
              <div><dt className="text-stone-700">Tür · semt</dt><dd className="font-medium">{speciesLabel[c.species]} · {c.areaName}</dd></div>
              <div><dt className="text-stone-700">İlan kodu</dt><dd className="font-mono">{c.publicId}</dd></div>
              <div><dt className="text-stone-700">Açılış</dt><dd>{formatDateTime(c.createdAtUtc)}</dd></div>
              <div><dt className="text-stone-700">Son görülme</dt><dd>{formatDateTime(item.lastSeenAtUtc)}</dd></div>
              <div><dt className="text-stone-700">Görüntülenme · ihbar</dt><dd>{formatCount(c.views)} · {formatCount(c.sightings)}</dd></div>
              <div><dt className="text-stone-700">Listede</dt><dd>{c.listedPublicly ? "Gösteriliyor" : "Sahibi gizledi"}</dd></div>
              {(item.contactPhone || item.contactEmail) && (
                <div className="sm:col-span-2">
                  <dt className="text-stone-700">Paylaşılan iletişim (sahibin rızasıyla)</dt>
                  <dd>{[item.contactPhone, item.contactEmail].filter(Boolean).join(" · ")}</dd>
                </div>
              )}
            </dl>
            {c.status !== "Removed" && (
              <a href={`${siteUrl}/kayip/${c.publicId}`} target="_blank" rel="noopener noreferrer"
                className="mt-3 inline-block text-sm font-medium text-blue-800 underline underline-offset-2">
                Herkese açık sayfayı aç<span className="sr-only"> (yeni sekmede)</span> ↗
              </a>
            )}
          </div>
        </div>
        {item.description && <p className="mt-4 whitespace-pre-line rounded-lg bg-stone-50 p-3 text-stone-900">{item.description}</p>}
      </Card>

      <Card>
        <h2 className="text-lg font-semibold text-stone-900">Bildirimler ({item.reports.length})</h2>
        {item.reports.length === 0 ? <p className="mt-2 text-sm text-stone-700">Bu ilan için bildirim yok.</p> : (
          <ul className="mt-3 flex flex-col gap-2">
            {item.reports.map((r) => (
              <li key={r.id} className="rounded-lg border border-stone-200 p-3 text-sm">
                <p><strong>{reasonLabel[r.reason]}</strong> · {formatDateTime(r.createdAtUtc)}
                  {r.resolvedAtUtc && <span className="text-stone-700"> · {r.resolution === "CaseRemoved" ? "ilan kaldırıldı" : "uygun bulundu"}</span>}
                  {!r.resolvedAtUtc && <span className="font-semibold text-red-800"> · bekliyor</span>}
                </p>
                {r.note && <p className="mt-1 whitespace-pre-line text-stone-800">{r.note}</p>}
              </li>
            ))}
          </ul>
        )}
      </Card>

      <Card>
        <h2 className="text-lg font-semibold text-stone-900">İşlem</h2>
        {removable ? (
          <form onSubmit={remove} className="mt-3 flex flex-col gap-3" noValidate>
            <label htmlFor="reason" className="text-sm font-medium text-stone-800">Kaldırma gerekçesi (sahibine e-postayla gönderilir)</label>
            <div className="flex flex-wrap gap-2" aria-label="Hazır gerekçeler">
              {REASON_TEMPLATES.map((t) => (
                <button key={t} type="button" onClick={() => setReason(t)}
                  className="min-h-11 rounded-full bg-stone-100 px-3 text-left text-xs text-stone-900 ring-1 ring-stone-300 hover:bg-stone-200 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-700">
                  {t}
                </button>
              ))}
            </div>
            <textarea id="reason" rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)}
              aria-invalid={reasonError ? true : undefined} aria-describedby={reasonError ? "reason-error" : undefined}
              className="rounded-lg border border-stone-400 p-3 text-base focus:border-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-700" />
            {reasonError && <p id="reason-error" className="text-sm font-medium text-red-800">{reasonError}</p>}
            <Button type="submit" variant="danger" busy={busy} className="self-start">İlanı yayından kaldır</Button>
          </form>
        ) : (
          <div className="mt-3 flex flex-col gap-3">
            <p className="text-sm text-stone-800">Kaldırma gerekçesi: {item.removalReason}</p>
            <Button variant="secondary" busy={busy} onClick={restore} className="self-start">Geri al (yeniden yayınla)</Button>
          </div>
        )}
      </Card>
    </div>
  );
}
