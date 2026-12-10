"use client";

import { ArrowLeft } from "lucide-react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useEffect, useState, useSyncExternalStore } from "react";
import { LocalTime } from "@/components/LocalTime";
import { Map, type MapMarker } from "@/components/map/Map";
import { Alert, Button, Card, Spinner } from "@/components/ui";
import { SightingList } from "@/features/sightings/SightingList";
import { ApiError, apiFetch, postJson } from "@/lib/api";
import { formatCoordinate, formatCount, speciesLabel } from "@/lib/format";
import type { CaseStatus, OwnerCase, Sighting } from "@/lib/types";
import { CaseEditPanel } from "./CaseEditPanel";
import { CaseLifecycleNotice, CaseVisibilitySettings } from "./OwnerCaseSettings";
import { ShareCase } from "./ShareCase";
import { CaseStatusBadge } from "./StatusBadge";

const subscribe = () => () => {};

export function CaseDetail() {
  const { id } = useParams<{ id: string }>();
  const [item, setItem] = useState<OwnerCase | null>(null);
  const [sightings, setSightings] = useState<Sighting[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [closing, setClosing] = useState<CaseStatus | null>(null);
  const [highlighted, setHighlighted] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);
  const [notifyBusy, setNotifyBusy] = useState(false);
  const [notifyError, setNotifyError] = useState<string | null>(null);
  const justCreated = useSyncExternalStore(
    subscribe,
    () => new URLSearchParams(window.location.search).has("yeni"),
    () => false,
  );

  const load = useCallback(async () => {
    setError(null);
    try {
      const [c, s] = await Promise.all([
        apiFetch<OwnerCase>(`/api/cases/${id}`),
        apiFetch<Sighting[]>(`/api/cases/${id}/sightings`),
      ]);
      setItem(c);
      setSightings(s);
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "Vaka yüklenemedi.");
    }
  }, [id]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- ilk yükleme
    void load();
  }, [load]);

  async function changeStatus(status: "Found" | "Closed") {
    const question =
      status === "Found"
        ? "Harika haber! İlan 'Bulundu' olarak kapanacak ve yeni ihbar alınmayacak. Onaylıyor musunuz?"
        : "İlan kapatılacak ve yeni ihbar alınmayacak. Bu işlem geri alınamaz. Onaylıyor musunuz?";
    if (!window.confirm(question)) return;

    setClosing(status);
    setActionError(null);
    try {
      const updated = await postJson<OwnerCase>(`/api/cases/${id}/status`, { status }, "PATCH");
      setItem(updated);
    } catch (e) {
      setActionError(e instanceof ApiError ? e.message : "Durum güncellenemedi.");
    } finally {
      setClosing(null);
    }
  }

  async function toggleNotifications(enabled: boolean) {
    setNotifyBusy(true);
    setNotifyError(null);
    try {
      setItem(await postJson<OwnerCase>(`/api/cases/${id}/notifications`, { enabled }, "PATCH"));
    } catch (e) {
      setNotifyError(e instanceof ApiError ? e.message : "Ayar kaydedilemedi.");
    } finally {
      setNotifyBusy(false);
    }
  }

  async function reloadCase() {
    try {
      setItem(await apiFetch<OwnerCase>(`/api/cases/${id}`));
    } catch {
      // ana hata yolu load() içinde
    }
  }

  if (error) {
    return (
      <Alert>
        {error} <Link href="/panel/vakalar" className="font-semibold underline">İlanlarıma dön</Link>
      </Alert>
    );
  }
  if (!item || !sightings) {
    return (
      <div className="flex items-center gap-2 py-10 text-stone-600" role="status">
        <Spinner /> Yükleniyor…
      </div>
    );
  }

  const markers: MapMarker[] = [
    { id: "case", point: item.lastSeenLocation, label: "Son görüldüğü yer", tone: "primary" },
    ...sightings.flatMap<MapMarker>((s) =>
      s.location
        ? [{ id: s.id, point: s.location, label: "İhbar", tone: s.id === highlighted ? "highlight" : "muted" }]
        : [],
    ),
  ];

  return (
    <div className="flex flex-col gap-5">
      <Link href="/panel/vakalar" className="inline-flex items-center gap-1 self-start rounded-lg text-sm font-medium text-stone-700 hover:text-stone-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800">
        <ArrowLeft aria-hidden className="size-4" /> İlanlarım
      </Link>

      {justCreated && item.status === "Open" && (
        <Alert tone="success">İlanınız yayında. Şimdi bağlantıyı WhatsApp grupları ve komşularınızla paylaşın.</Alert>
      )}

      <CaseLifecycleNotice item={item} onChange={setItem} />

      <Card>
        <div className="flex gap-4">
          {item.photoUrl ? (
            // eslint-disable-next-line @next/next/no-img-element -- API'den akıtılan görsel
            <img src={item.photoUrl} alt={`${item.petName} fotoğrafı`} className="size-24 shrink-0 rounded-2xl object-cover sm:size-32" />
          ) : (
            <div className="flex size-24 shrink-0 items-center justify-center rounded-xl bg-stone-100 text-4xl" aria-hidden>
              {item.species === "Cat" ? "🐈" : "🐕"}
            </div>
          )}
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="text-2xl font-bold text-stone-900">{item.petName}</h1>
              <CaseStatusBadge status={item.status} />
            </div>
            <p className="text-sm text-stone-600">
              {speciesLabel[item.species]} · {item.areaName}
            </p>
            <p className="text-sm text-stone-600">
              Son görülme: <LocalTime value={item.lastSeenAtUtc} />
            </p>
            {item.closedAtUtc && (
              <p className="text-sm text-stone-600">
                Kapanış: <LocalTime value={item.closedAtUtc} />
              </p>
            )}
            <p className="text-sm text-stone-600">
              <span aria-hidden>👁 </span>{formatCount(item.viewCount)} kez görüntülendi
            </p>
          </div>
        </div>
        {item.description && <p className="mt-4 whitespace-pre-line text-stone-800">{item.description}</p>}
        {item.status === "Open" && !editing && (
          <div className="mt-4">
            <Button variant="secondary" className="min-h-9 py-1" onClick={() => setEditing(true)}>
              İlanı düzenle
            </Button>
          </div>
        )}
      </Card>

      {item.status === "Open" && editing && (
        <Card>
          <h2 className="mb-3 text-lg font-semibold text-stone-900">İlanı düzenle</h2>
          <CaseEditPanel item={item} onSaved={setItem} onConflict={reloadCase} onClose={() => setEditing(false)} />
        </Card>
      )}

      <Card>
        <div className="flex items-start justify-between gap-4">
          <div>
            <h2 className="text-lg font-semibold text-stone-900">İhbar bildirimleri</h2>
            <p className="mt-1 text-sm text-stone-600">
              Yeni ihbar gelince e-posta alırsınız. İlk ihbar hemen, sonraki 15 dakikadakiler tek bir özet e-postada
              gönderilir. E-postada konum ve iletişim bilgisi yer almaz.
            </p>
          </div>
          <label className="flex shrink-0 cursor-pointer items-center gap-2 text-sm font-medium text-stone-800">
            <input
              type="checkbox"
              role="switch"
              className="size-5 accent-amber-700"
              checked={item.notifyOnNewSightings}
              disabled={notifyBusy}
              aria-checked={item.notifyOnNewSightings}
              onChange={(e) => toggleNotifications(e.target.checked)}
            />
            {item.notifyOnNewSightings ? "Açık" : "Kapalı"}
          </label>
        </div>
        {notifyError && <p className="mt-2 text-xs font-medium text-red-700">{notifyError}</p>}
      </Card>

      {item.status === "Open" && (
        <Card>
          <h2 className="mb-3 text-lg font-semibold text-stone-900">Görünürlük ve iletişim</h2>
          <CaseVisibilitySettings item={item} onChange={setItem} />
        </Card>
      )}

      {item.status === "Open" && (
        <Card>
          <h2 className="mb-3 text-lg font-semibold text-stone-900">Paylaş</h2>
          <ShareCase publicId={item.publicId} petName={item.petName} />
        </Card>
      )}

      <Card>
        <h2 className="text-lg font-semibold text-stone-900">Harita</h2>
        <p className="mb-3 text-xs text-stone-600">
          Turuncu: son görüldüğü yer ({formatCoordinate(item.lastSeenLocation.latitude)},{" "}
          {formatCoordinate(item.lastSeenLocation.longitude)}) · Gri: ihbarlar (tam konum yalnız size görünür)
        </p>
        <Map center={item.lastSeenLocation} zoom={14} markers={markers} ariaLabel="Son görülme yeri ve ihbarların haritası" />
      </Card>

      <Card>
        <h2 className="mb-3 text-lg font-semibold text-stone-900">
          İhbarlar <span className="text-sm font-normal text-stone-600">({sightings.length})</span>
        </h2>
        <SightingList
          caseId={item.id}
          sightings={sightings}
          onChange={(updated) =>
            setSightings((list) => list?.map((s) => (s.id === updated.id ? updated : s)) ?? null)
          }
          onFocus={setHighlighted}
        />
      </Card>

      <Card>
        <h2 className="text-lg font-semibold text-stone-900">Vaka durumu</h2>
        {item.status === "Open" || item.status === "Archived" ? (
          <>
            <p className="mt-1 text-sm text-stone-600">
              Dostunuz bulunduğunda ilanı kapatın. Herkese açık sayfa bulunma durumunu gösterir ve yeni ihbar almaz.
            </p>
            {actionError && (
              <div className="mt-3">
                <Alert>{actionError}</Alert>
              </div>
            )}
            <div className="mt-4 grid grid-cols-1 gap-2 sm:grid-cols-2">
              <Button onClick={() => changeStatus("Found")} busy={closing === "Found"} disabled={closing !== null}>
                🎉 Bulundu
              </Button>
              <Button variant="danger" onClick={() => changeStatus("Closed")} busy={closing === "Closed"} disabled={closing !== null}>
                İlanı kapat
              </Button>
            </div>
          </>
        ) : (
          <p className="mt-1 text-sm text-stone-600">
            {item.status === "Removed" ? "Bu ilan yayından kaldırıldı" : "Bu ilan kapandı"}; yeni ihbar alınmıyor.
            Mevcut ihbarları incelemeye devam edebilirsiniz.
          </p>
        )}
      </Card>
    </div>
  );
}
