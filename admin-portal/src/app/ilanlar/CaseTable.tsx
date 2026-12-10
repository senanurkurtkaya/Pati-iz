"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { Alert, Button, Loading, StatusBadge } from "@/components/ui";
import { ApiError, apiFetch } from "@/lib/api";
import { formatCount, formatDateTime, speciesLabel, statusLabel, type CasePage, type CaseStatus } from "@/lib/types";

const STATUSES: CaseStatus[] = ["Open", "Archived", "Removed", "Found", "Closed"];

/** İlan arama (ad, semt veya ilan kodu) ve duruma göre filtre. Durum adres çubuğunda tutulur. */
export function CaseTable() {
  const router = useRouter();
  const params = useSearchParams();
  const q = params.get("q") ?? "";
  const status = (params.get("status") ?? "") as CaseStatus | "";
  const page = Math.max(1, Number(params.get("sayfa") ?? 1) || 1);
  const [query, setQuery] = useState(q);
  const [data, setData] = useState<CasePage | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const search = new URLSearchParams({ page: String(page) });
    if (q) search.set("q", q);
    if (status) search.set("status", status);
    let cancelled = false;
    apiFetch<CasePage>(`/api/admin/cases?${search}`)
      .then((d) => { if (!cancelled) { setData(d); setError(null); } })
      .catch((e) => { if (!cancelled) setError(e instanceof ApiError ? e.message : "İlanlar yüklenemedi."); });
    return () => { cancelled = true; };
  }, [q, status, page]);

  function navigate(next: { q?: string; status?: string; sayfa?: number }) {
    const search = new URLSearchParams();
    const nq = next.q ?? q;
    const ns = next.status ?? status;
    if (nq) search.set("q", nq);
    if (ns) search.set("status", ns);
    if (next.sayfa && next.sayfa > 1) search.set("sayfa", String(next.sayfa));
    setData(null);
    router.push(`/ilanlar${search.size ? `?${search}` : ""}`);
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    navigate({ q: query.trim(), sayfa: 1 });
  }

  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;

  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-2xl font-bold text-stone-900">İlanlar</h1>
      <form role="search" onSubmit={submit} className="flex flex-col gap-3 rounded-xl bg-white p-4 ring-1 ring-stone-200 sm:flex-row sm:items-end">
        <div className="flex flex-1 flex-col gap-1">
          <label htmlFor="q" className="text-sm font-medium text-stone-800">Ara</label>
          <input id="q" type="search" value={query} maxLength={60} onChange={(e) => setQuery(e.target.value)}
            placeholder="Hayvan adı, semt veya ilan kodu"
            className="min-h-11 rounded-lg border border-stone-400 px-3 text-base placeholder:text-stone-500 focus:border-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-700" />
        </div>
        <div className="flex flex-col gap-1">
          <label htmlFor="status" className="text-sm font-medium text-stone-800">Durum</label>
          <select id="status" value={status} onChange={(e) => navigate({ status: e.target.value, sayfa: 1 })}
            className="min-h-11 rounded-lg border border-stone-400 bg-white px-3 text-base focus:border-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-700">
            <option value="">Tümü</option>
            {STATUSES.map((s) => <option key={s} value={s}>{statusLabel[s]}</option>)}
          </select>
        </div>
        <Button type="submit">Ara</Button>
      </form>

      {error && <Alert>{error}</Alert>}
      {!data ? <Loading /> : (
        <>
          <p className="text-sm text-stone-700" role="status">{formatCount(data.total)} ilan bulundu.</p>
          <div className="overflow-x-auto rounded-xl bg-white ring-1 ring-stone-200">
            <table className="w-full min-w-[720px] text-left text-sm">
              <caption className="sr-only">İlan listesi</caption>
              <thead className="border-b border-stone-200 bg-stone-50 text-stone-800">
                <tr>
                  <th scope="col" className="p-3 font-semibold">İlan</th>
                  <th scope="col" className="p-3 font-semibold">Durum</th>
                  <th scope="col" className="p-3 font-semibold">Açılış</th>
                  <th scope="col" className="p-3 text-right font-semibold">Görüntülenme</th>
                  <th scope="col" className="p-3 text-right font-semibold">İhbar</th>
                  <th scope="col" className="p-3 text-right font-semibold">Bekleyen bildirim</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((c) => (
                  <tr key={c.id} className="border-b border-stone-100 last:border-0">
                    <td className="p-3">
                      <Link href={`/ilanlar/${c.id}`} className="font-semibold text-stone-900 underline underline-offset-2 hover:text-blue-800">
                        {c.petName}
                      </Link>
                      <span className="block text-xs text-stone-700">
                        {speciesLabel[c.species]} · {c.areaName}{!c.listedPublicly && " · listede gizli"}
                      </span>
                    </td>
                    <td className="p-3"><StatusBadge status={c.status} /></td>
                    <td className="p-3 text-stone-800">{formatDateTime(c.createdAtUtc)}</td>
                    <td className="p-3 text-right tabular-nums">{formatCount(c.views)}</td>
                    <td className="p-3 text-right tabular-nums">{formatCount(c.sightings)}</td>
                    <td className={c.pendingReports > 0 ? "p-3 text-right font-bold text-red-800 tabular-nums" : "p-3 text-right tabular-nums"}>
                      {formatCount(c.pendingReports)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {pages > 1 && (
            <nav aria-label="Sayfalar" className="flex items-center justify-between gap-2">
              <Button variant="secondary" disabled={page <= 1} onClick={() => navigate({ sayfa: page - 1 })}>← Önceki</Button>
              <span className="text-sm text-stone-800">Sayfa {page} / {pages}</span>
              <Button variant="secondary" disabled={page >= pages} onClick={() => navigate({ sayfa: page + 1 })}>Sonraki →</Button>
            </nav>
          )}
        </>
      )}
    </div>
  );
}
