"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { LocalTime } from "@/components/LocalTime";
import { Alert, Button, Card, Spinner } from "@/components/ui";
import { ApiError, apiFetch } from "@/lib/api";
import { speciesLabel } from "@/lib/format";
import type { OwnerCase } from "@/lib/types";
import { CaseStatusBadge } from "./StatusBadge";

export function CaseList() {
  const [cases, setCases] = useState<OwnerCase[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    setError(null);
    try {
      setCases(await apiFetch<OwnerCase[]>("/api/cases/mine"));
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "Vakalar yüklenemedi.");
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- ilk yükleme
    void load();
  }, [load]);

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center justify-between gap-3">
        <h1 className="text-2xl font-bold text-stone-900">Vakalarım</h1>
        <Link
          href="/panel/vakalar/yeni"
          className="inline-flex min-h-11 items-center rounded-xl bg-amber-600 px-4 text-sm font-semibold text-white hover:bg-amber-700"
        >
          + Yeni ilan
        </Link>
      </div>

      {error && (
        <Alert>
          {error}{" "}
          <Button variant="ghost" onClick={load} className="ml-2 min-h-0 px-2 py-1 underline">
            Tekrar dene
          </Button>
        </Alert>
      )}

      {!cases && !error && (
        <div className="flex items-center gap-2 py-10 text-stone-500" role="status">
          <Spinner /> Yükleniyor…
        </div>
      )}

      {cases?.length === 0 && (
        <Card>
          <p className="text-stone-700">Henüz bir ilanınız yok.</p>
          <p className="mt-1 text-sm text-stone-500">Kaybolan dostunuz için ilk ilanı açın ve bağlantıyı paylaşın.</p>
        </Card>
      )}

      <ul className="flex flex-col gap-3">
        {cases?.map((c) => (
          <li key={c.id}>
            <Link
              href={`/panel/vakalar/${c.id}`}
              className="flex items-center gap-4 rounded-2xl bg-white p-3 shadow-sm ring-1 ring-stone-200 hover:ring-amber-400"
            >
              {c.photoUrl ? (
                // eslint-disable-next-line @next/next/no-img-element -- API'den akıtılan görsel
                <img src={c.photoUrl} alt="" className="size-16 shrink-0 rounded-xl object-cover" />
              ) : (
                <div className="flex size-16 shrink-0 items-center justify-center rounded-xl bg-stone-100 text-2xl" aria-hidden>
                  {c.species === "Cat" ? "🐈" : "🐕"}
                </div>
              )}
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="truncate font-semibold text-stone-900">{c.petName}</span>
                  <CaseStatusBadge status={c.status} />
                </div>
                <p className="truncate text-sm text-stone-600">
                  {speciesLabel[c.species]} · {c.areaName}
                </p>
                <p className="text-xs text-stone-500">
                  Son görülme: <LocalTime value={c.lastSeenAtUtc} />
                </p>
              </div>
              {c.pendingSightingCount > 0 && (
                <span className="shrink-0 rounded-full bg-sky-600 px-2.5 py-1 text-xs font-bold text-white">
                  {c.pendingSightingCount} yeni
                </span>
              )}
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}
