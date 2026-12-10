"use client";

import { useState } from "react";
import { LocalTime } from "@/components/LocalTime";
import { Button } from "@/components/ui";
import { SightingStatusBadge } from "@/features/cases/StatusBadge";
import { ApiError, postJson } from "@/lib/api";
import { formatCoordinate } from "@/lib/format";
import type { Sighting, SightingStatus } from "@/lib/types";

export function SightingList({
  caseId,
  sightings,
  onChange,
  onFocus,
}: {
  caseId: string;
  sightings: Sighting[];
  onChange: (sighting: Sighting) => void;
  onFocus: (sightingId: string | null) => void;
}) {
  if (sightings.length === 0) {
    return <p className="text-sm text-stone-600">Henüz ihbar yok. Bağlantıyı paylaştıkça gelen ihbarlar burada görünür.</p>;
  }
  return (
    <ul className="flex flex-col gap-3">
      {sightings.map((s) => (
        <SightingItem key={s.id} caseId={caseId} sighting={s} onChange={onChange} onFocus={onFocus} />
      ))}
    </ul>
  );
}

function SightingItem({
  caseId,
  sighting,
  onChange,
  onFocus,
}: {
  caseId: string;
  sighting: Sighting;
  onChange: (sighting: Sighting) => void;
  onFocus: (sightingId: string | null) => void;
}) {
  const [busy, setBusy] = useState<SightingStatus | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function review(status: SightingStatus) {
    setBusy(status);
    setError(null);
    try {
      onChange(await postJson<Sighting>(`/api/cases/${caseId}/sightings/${sighting.id}/status`, { status }, "PATCH"));
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "Güncellenemedi.");
    } finally {
      setBusy(null);
    }
  }

  const loc = sighting.location;
  const mapsUrl = loc
    ? `https://www.openstreetmap.org/?mlat=${loc.latitude}&mlon=${loc.longitude}#map=18/${loc.latitude}/${loc.longitude}`
    : null;

  return (
    <li
      className="rounded-xl border border-stone-200 p-3"
      onMouseEnter={() => onFocus(sighting.id)}
      onMouseLeave={() => onFocus(null)}
    >
      <div className="flex gap-3">
        {sighting.photoUrl && (
          <a href={sighting.photoUrl} target="_blank" rel="noopener" className="shrink-0">
            {/* eslint-disable-next-line @next/next/no-img-element -- sahibe özel, API'den akıtılan görsel */}
            <img src={sighting.photoUrl} alt="İhbar fotoğrafı" className="size-20 rounded-lg object-cover" />
          </a>
        )}
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <SightingStatusBadge status={sighting.status} />
            <span className="text-sm text-stone-700">
              Görülme: <LocalTime value={sighting.seenAtUtc} />
            </span>
          </div>
          {sighting.note && <p className="mt-1 whitespace-pre-line text-sm text-stone-800">{sighting.note}</p>}
          {sighting.reporterContact && (
            <p className="mt-1 text-sm text-stone-800">
              İletişim: <span className="font-medium">{sighting.reporterContact}</span>{" "}
              <span className="text-xs text-stone-600">(ihbarcı paylaşmaya onay verdi)</span>
            </p>
          )}
          <p className="mt-1 text-xs text-stone-600">
            {loc && mapsUrl ? (
              <>
                Konum: {formatCoordinate(loc.latitude)}, {formatCoordinate(loc.longitude)} ·{" "}
                <a href={mapsUrl} target="_blank" rel="noopener noreferrer" className="underline">
                  haritada aç
                </a>
              </>
            ) : (
              <>Konum saklama süresi dolduğu için silindi</>
            )}{" "}
            · Gönderim: <LocalTime value={sighting.createdAtUtc} />
          </p>
        </div>
      </div>
      <div className="mt-3 flex flex-wrap gap-2">
        <Button
          variant="secondary"
          className="min-h-9 py-1"
          busy={busy === "Relevant"}
          disabled={busy !== null || sighting.status === "Relevant"}
          onClick={() => review("Relevant")}
        >
          İlgili
        </Button>
        <Button
          variant="secondary"
          className="min-h-9 py-1"
          busy={busy === "Dismissed"}
          disabled={busy !== null || sighting.status === "Dismissed"}
          onClick={() => review("Dismissed")}
        >
          İlgisiz
        </Button>
        {sighting.status !== "Pending" && (
          <Button variant="ghost" className="min-h-9 py-1" disabled={busy !== null} onClick={() => review("Pending")}>
            Geri al
          </Button>
        )}
      </div>
      {error && <p className="mt-2 text-xs font-medium text-red-700">{error}</p>}
    </li>
  );
}
