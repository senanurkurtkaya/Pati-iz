"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Plus, Search, SearchX, X } from "lucide-react";
import { Alert, Button, ButtonLink, EmptyState, PageHeader, cx } from "@/components/ui";
import { ApiError, apiFetch } from "@/lib/api";
import { speciesLabel } from "@/lib/format";
import type { PublicCaseCard, PublicCaseList, Species } from "@/lib/types";
import { LostPetCard, LostPetCardSkeleton } from "./LostPetCard";

const FILTERS: Array<{ value: Species | ""; label: string }> = [
  { value: "", label: "Hepsi" },
  { value: "Cat", label: "🐈 Kediler" },
  { value: "Dog", label: "🐕 Köpekler" },
];

const AREA_MIN = 2;
const AREA_MAX = 60;

function listUrl(species: Species | "", area: string, cursor: string | null): string {
  const query = new URLSearchParams();
  if (species) query.set("species", species);
  if (area) query.set("area", area);
  if (cursor) query.set("cursor", cursor);
  const qs = query.toString();
  return `/api/public/cases${qs ? `?${qs}` : ""}`;
}

/**
 * Paylaşılan açık kayıp ilanları kartlar hâlinde. Kartta hayvanın adı, türü, fotoğrafı, sahibin yazdığı
 * semt/mahalle ve son görülme zamanı bulunur; harita konumu yalnızca ilan sayfasında yaklaşık olarak gösterilir.
 */
export function LostPetGallery() {
  const [species, setSpecies] = useState<Species | "">("");
  /** Uygulanmış semt araması (API'ye giden). */
  const [area, setArea] = useState("");
  /** Kutudaki metin (henüz aranmamış olabilir). */
  const [areaInput, setAreaInput] = useState("");
  const [areaError, setAreaError] = useState<string | null>(null);
  const [items, setItems] = useState<PublicCaseCard[] | null>(null);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async (filter: Species | "", areaQuery: string, cursor: string | null) => {
    setError(null);
    try {
      const page = await apiFetch<PublicCaseList>(listUrl(filter, areaQuery, cursor));
      setItems((current) => (cursor && current ? [...current, ...page.items] : page.items));
      setNextCursor(page.nextCursor);
    } catch (e) {
      setError(
        e instanceof ApiError && e.status === 429
          ? "Çok fazla istek gönderildi. Lütfen bir dakika sonra tekrar deneyin."
          : "İlanlar yüklenemedi. Bağlantınızı kontrol edip tekrar deneyin.",
      );
      setItems((current) => current ?? []);
    }
  }, []);

  useEffect(() => {
    // Filtre değişince ilk sayfayı API'den yükle (harici sistemle senkronizasyon).
    // eslint-disable-next-line react-hooks/set-state-in-effect
    void load(species, area, null);
  }, [species, area, load]);

  async function loadMore() {
    setLoadingMore(true);
    await load(species, area, nextCursor);
    setLoadingMore(false);
  }

  function searchArea(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const value = areaInput.trim();
    if (value && (value.length < AREA_MIN || value.length > AREA_MAX)) {
      setAreaError(`En az ${AREA_MIN}, en fazla ${AREA_MAX} karakter yazın.`);
      return;
    }
    setAreaError(null);
    if (value === area) return;
    setItems(null);
    setArea(value);
  }

  function clearArea() {
    setAreaInput("");
    setAreaError(null);
    if (!area) return;
    setItems(null);
    setArea("");
  }

  const emptyMessage = [
    "Şu anda",
    area ? `“${area}” için` : null,
    "açık bir kayıp",
    species ? speciesLabel[species].toLowerCase() : null,
    "ilanı yok.",
  ].filter(Boolean).join(" ");

  const filtered = Boolean(area || species);

  return (
    <div className="flex flex-col gap-8">
      <PageHeader
        eyebrow="Hâlâ aranıyorlar"
        title="Kayıp ilanları"
        description={
          <p>
            Birini gördüyseniz kartına dokunun ve hesap açmadan nerede gördüğünüzü bildirin. Gördüğünüz yere göre
            aramak için{" "}
            <Link href="/gordum" className="font-semibold text-amber-800 underline underline-offset-4 hover:text-amber-950">
              Bir hayvan gördüm
            </Link>{" "}
            sayfasını kullanın.
          </p>
        }
        actions={
          <ButtonLink href="/panel/vakalar/yeni" className="sm:hidden">
            <Plus aria-hidden className="size-4" strokeWidth={2.5} /> İlan aç
          </ButtonLink>
        }
      />

      <div className="flex flex-col gap-3 rounded-3xl bg-white p-3 shadow-card ring-1 ring-stone-200/80 sm:p-4 lg:flex-row lg:items-start">
        <form role="search" aria-label="İlanlarda semt araması" onSubmit={searchArea} className="flex flex-1 flex-col gap-1.5">
          <label htmlFor="area-search" className="sr-only">Semt veya mahalle</label>
          <div className="flex gap-2">
            <div className="relative min-w-0 flex-1">
              <Search aria-hidden className="pointer-events-none absolute left-3.5 top-1/2 size-5 -translate-y-1/2 text-stone-500" />
              <input
                id="area-search"
                type="search"
                value={areaInput}
                onChange={(e) => setAreaInput(e.target.value)}
                maxLength={AREA_MAX}
                placeholder="Semt veya mahalle ara (ör. Kadıköy, Moda)"
                autoComplete="off"
                aria-invalid={areaError ? true : undefined}
                aria-describedby={areaError ? "area-search-error" : undefined}
                className="min-h-12 w-full min-w-0 rounded-2xl border border-stone-500 bg-white pl-11 pr-3 text-base text-stone-900 placeholder:text-stone-600 focus:border-amber-700 focus:outline-none focus:ring-4 focus:ring-amber-600/25"
              />
            </div>
            <Button type="submit" size="lg" className="shrink-0 rounded-2xl">Ara</Button>
          </div>
          {areaError && <p id="area-search-error" className="px-1 text-sm text-red-800">{areaError}</p>}
        </form>

        <div role="radiogroup" aria-label="Türe göre filtrele" className="flex gap-1 rounded-2xl bg-stone-100 p-1">
          {FILTERS.map((f) => (
            <button
              key={f.value || "all"}
              type="button"
              role="radio"
              aria-checked={species === f.value}
              onClick={() => {
                if (species === f.value) return;
                setItems(null);
                setSpecies(f.value);
              }}
              className={cx(
                "min-h-10 flex-1 rounded-xl px-4 text-sm font-semibold transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800 lg:flex-none",
                species === f.value ? "bg-white text-stone-900 shadow-sm ring-1 ring-stone-300" : "text-stone-700 hover:text-stone-900",
              )}
            >
              {f.label}
            </button>
          ))}
        </div>
      </div>

      {area && (
        <p className="-mt-4 flex flex-wrap items-center gap-2 text-sm text-stone-700">
          <span>
            Arama: <strong className="text-stone-900">“{area}”</strong>
          </span>
          <button type="button" onClick={clearArea}
            className="inline-flex min-h-9 items-center gap-1 rounded-full bg-stone-200/70 px-3 font-medium text-stone-800 hover:bg-stone-200 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800">
            <X aria-hidden className="size-3.5" /> Aramayı temizle
          </button>
        </p>
      )}

      <p className="sr-only" role="status" aria-live="polite">
        {items === null ? "" : items.length === 0 ? emptyMessage : `${items.length} ilan gösteriliyor${nextCursor ? ", daha fazlası var" : ""}.`}
      </p>

      {error && <Alert>{error}</Alert>}

      {items === null ? (
        <ul aria-hidden className="grid grid-cols-1 gap-5 min-[480px]:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
          {Array.from({ length: 8 }, (_, i) => <li key={i}><LostPetCardSkeleton /></li>)}
        </ul>
      ) : items.length === 0 && !error ? (
        <EmptyState
          icon={<SearchX className="size-7" />}
          title={filtered ? "Sonuç bulunamadı" : "Şu anda açık ilan yok"}
          action={
            filtered ? (
              <Button variant="secondary" onClick={() => { clearArea(); setItems(null); setSpecies(""); }}>
                Filtreleri temizle
              </Button>
            ) : undefined
          }
        >
          {emptyMessage}
        </EmptyState>
      ) : (
        <ul className="grid grid-cols-1 gap-5 min-[480px]:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4" aria-label="Kayıp ilanları">
          {items.map((c) => (
            <li key={c.publicId}>
              <LostPetCard item={c} />
            </li>
          ))}
        </ul>
      )}

      {nextCursor && (
        <Button type="button" variant="secondary" size="lg" busy={loadingMore} onClick={loadMore} className="self-center">
          Daha fazla göster
        </Button>
      )}
    </div>
  );
}
