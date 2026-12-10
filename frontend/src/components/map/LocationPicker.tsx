"use client";

import { useState } from "react";
import { formatCoordinate } from "@/lib/format";
import type { GeoPoint } from "@/lib/types";
import { Button } from "../ui";
import { Map } from "./Map";

/** Varsayılan görünüm: İstanbul. Kullanıcı haritaya dokunarak veya cihaz konumuyla seçer. */
export const DEFAULT_CENTER: GeoPoint = { latitude: 41.0082, longitude: 28.9784 };

export function LocationPicker({
  id,
  label,
  help,
  value,
  onChange,
  error,
  initialCenter,
}: {
  id: string;
  label: string;
  help: string;
  value: GeoPoint | null;
  onChange: (point: GeoPoint) => void;
  error?: string;
  initialCenter?: GeoPoint;
}) {
  const [center, setCenter] = useState<GeoPoint>(initialCenter ?? DEFAULT_CENTER);
  const [locating, setLocating] = useState(false);
  const [geoError, setGeoError] = useState<string | null>(null);

  function useDeviceLocation() {
    if (!("geolocation" in navigator)) {
      setGeoError("Tarayıcınız konum paylaşımını desteklemiyor. Haritadan seçebilirsiniz.");
      return;
    }
    setLocating(true);
    setGeoError(null);
    navigator.geolocation.getCurrentPosition(
      (position) => {
        const point = { latitude: position.coords.latitude, longitude: position.coords.longitude };
        setCenter(point);
        onChange(point);
        setLocating(false);
      },
      () => {
        setGeoError("Konumunuz alınamadı. Haritaya dokunarak seçebilirsiniz.");
        setLocating(false);
      },
      { enableHighAccuracy: true, timeout: 10_000 },
    );
  }

  return (
    <fieldset
      id={id}
      className="flex flex-col gap-2"
      data-invalid={error ? "true" : undefined}
      aria-describedby={error || geoError ? `${id}-help ${id}-error` : `${id}-help`}
    >
      <legend className="text-sm font-medium text-stone-800">{label}</legend>
      <p id={`${id}-help`} className="text-xs text-stone-600">
        {help}
      </p>
      <Map
        center={center}
        zoom={13}
        markers={value ? [{ id: "picked", point: value, label: "Seçilen konum" }] : []}
        onPick={onChange}
        ariaLabel={`${label}: haritaya dokunarak konum seçin`}
      />
      <div className="flex flex-wrap items-center gap-3">
        <Button type="button" variant="secondary" busy={locating} onClick={useDeviceLocation}>
          Konumumu kullan
        </Button>
        <span className="text-sm text-stone-700" aria-live="polite">
          {value
            ? `Seçildi: ${formatCoordinate(value.latitude)}, ${formatCoordinate(value.longitude)}`
            : "Henüz konum seçilmedi."}
        </span>
      </div>
      {(error || geoError) && <p id={`${id}-error`} className="text-xs font-medium text-red-800">{error ?? geoError}</p>}
    </fieldset>
  );
}
