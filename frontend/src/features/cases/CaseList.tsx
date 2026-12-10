"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { LocalTime } from "@/components/LocalTime";
import { ChevronRight, PawPrint, Plus } from "lucide-react";
import { Alert, Button, ButtonLink, EmptyState, Loading, PageHeader } from "@/components/ui";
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
    <div className="flex flex-col gap-6">
      <PageHeader
        title="İlanlarım"
        description="İhbarları inceleyin, ilanı güncelleyin, bulunduğunda kapatın."
        actions={
          <ButtonLink href="/panel/vakalar/yeni">
            <Plus aria-hidden className="size-4" strokeWidth={2.5} /> Yeni ilan
          </ButtonLink>
        }
      />

      {error && (
        <Alert>
          {error}{" "}
          <Button variant="ghost" onClick={load} className="ml-2 min-h-0 px-2 py-1 underline">
            Tekrar dene
          </Button>
        </Alert>
      )}

      {!cases && !error && <Loading />}

      {cases?.length === 0 && (
        <EmptyState
          icon={<PawPrint className="size-7" />}
          title="Henüz bir ilanınız yok"
          action={<ButtonLink href="/panel/vakalar/yeni">İlk ilanı aç</ButtonLink>}
        >
          Kaybolan dostunuz için ilan açın ve bağlantıyı mahalle gruplarında paylaşın.
        </EmptyState>
      )}

      <ul className="flex flex-col gap-3">
        {cases?.map((c) => (
          <li key={c.id}>
            <Link
              href={`/panel/vakalar/${c.id}`}
              className="group flex items-center gap-4 rounded-3xl bg-white p-3 pr-4 shadow-card ring-1 ring-stone-200/80 transition hover:-translate-y-0.5 hover:shadow-lift focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800"
            >
              {c.photoUrl ? (
                // eslint-disable-next-line @next/next/no-img-element -- API'den akıtılan görsel
                <img src={c.photoUrl} alt="" className="size-20 shrink-0 rounded-2xl object-cover" />
              ) : (
                <div className="flex size-20 shrink-0 items-center justify-center rounded-2xl bg-gradient-to-br from-amber-50 to-orange-100 text-3xl" aria-hidden>
                  {c.species === "Cat" ? "🐈" : "🐕"}
                </div>
              )}
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="truncate text-lg font-bold text-stone-900 group-hover:text-amber-800">{c.petName}</span>
                  <CaseStatusBadge status={c.status} />
                </div>
                <p className="truncate text-sm text-stone-600">
                  {speciesLabel[c.species]} · {c.areaName}
                </p>
                <p className="text-xs text-stone-600">
                  Son görülme: <LocalTime value={c.lastSeenAtUtc} />
                </p>
              </div>
              {c.pendingSightingCount > 0 && (
                <span className="shrink-0 rounded-full bg-sky-700 px-2.5 py-1 text-xs font-bold text-white">
                  {c.pendingSightingCount} yeni ihbar
                </span>
              )}
              <ChevronRight aria-hidden className="size-5 shrink-0 text-stone-400 transition group-hover:translate-x-0.5 group-hover:text-amber-700" />
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}
