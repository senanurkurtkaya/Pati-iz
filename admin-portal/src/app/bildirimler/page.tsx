"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Alert, Button, Card, Loading, StatusBadge } from "@/components/ui";
import { ApiError, apiFetch, postJson } from "@/lib/api";
import { formatDateTime, reasonLabel, type ReportItem } from "@/lib/types";

/** Bekleyen bildirimler kuyruğu (eskiden yeniye). "Uygun" bildirimi kapatır; kaldırma ilan sayfasından yapılır. */
export default function ReportsPage() {
  const [pendingOnly, setPendingOnly] = useState(true);
  const [items, setItems] = useState<ReportItem[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const load = useCallback(async (pending: boolean) => {
    setError(null);
    try {
      setItems(await apiFetch<ReportItem[]>(`/api/admin/reports?pendingOnly=${pending}`));
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "Bildirimler yüklenemedi.");
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- filtre değişince API'den yükle
    void load(pendingOnly);
  }, [pendingOnly, load]);

  async function dismiss(report: ReportItem) {
    setBusyId(report.id);
    setMessage(null);
    try {
      await postJson(`/api/admin/reports/${report.id}/dismiss`);
      setMessage(`"${report.petName}" ilanına ait bildirim uygun bulunarak kapatıldı.`);
      await load(pendingOnly);
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "İşlem yapılamadı.");
    } finally {
      setBusyId(null);
    }
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-bold text-stone-900">Bildirimler</h1>
        <label className="flex min-h-11 cursor-pointer items-center gap-2 text-sm text-stone-800">
          <input type="checkbox" checked={pendingOnly} onChange={(e) => { setItems(null); setPendingOnly(e.target.checked); }}
            className="size-5 accent-stone-900" />
          Yalnız bekleyenler
        </label>
      </div>
      {message && <Alert tone="success">{message}</Alert>}
      {error && <Alert>{error}</Alert>}
      {items === null ? <Loading /> : items.length === 0 ? (
        <Card><p className="text-stone-700">{pendingOnly ? "Bekleyen bildirim yok. 🎉" : "Henüz bildirim yok."}</p></Card>
      ) : (
        <ul className="flex flex-col gap-3" aria-label="Bildirim listesi">
          {items.map((r) => (
            <li key={r.id}>
              <Card>
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div className="min-w-0">
                    <p className="font-semibold text-stone-900">
                      <Link href={`/ilanlar/${r.caseId}`} className="underline underline-offset-2 hover:text-blue-800">{r.petName}</Link>{" "}
                      <StatusBadge status={r.caseStatus} />
                    </p>
                    <p className="mt-1 text-sm text-stone-800"><strong>{reasonLabel[r.reason]}</strong> · {formatDateTime(r.createdAtUtc)}</p>
                    {r.note && <p className="mt-2 whitespace-pre-line rounded-lg bg-stone-100 p-3 text-sm text-stone-800">{r.note}</p>}
                    {r.resolvedAtUtc && (
                      <p className="mt-2 text-xs text-stone-700">
                        {r.resolution === "CaseRemoved" ? "İlan kaldırıldı" : "Uygun bulundu"} · {formatDateTime(r.resolvedAtUtc)}
                      </p>
                    )}
                  </div>
                  {!r.resolvedAtUtc && (
                    <div className="flex flex-wrap gap-2">
                      <Link href={`/ilanlar/${r.caseId}`}
                        className="inline-flex min-h-11 items-center rounded-lg bg-white px-4 text-sm font-semibold text-stone-900 ring-1 ring-stone-400 hover:bg-stone-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-700">
                        İncele
                      </Link>
                      <Button variant="secondary" busy={busyId === r.id} disabled={busyId !== null} onClick={() => dismiss(r)}>
                        Uygun, kapat
                      </Button>
                    </div>
                  )}
                </div>
              </Card>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
