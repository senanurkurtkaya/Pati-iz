"use client";

import { Map } from "@/components/map/Map";
import type { GeoPoint } from "@/lib/types";

/** Herkese açık sayfa: işaretçi yerine yalnız yaklaşık bölge dairesi. */
export function PublicCaseMap({ center, radiusMeters }: { center: GeoPoint; radiusMeters: number }) {
  return (
    <Map
      center={center}
      zoom={14}
      circle={{ center, radiusMeters }}
      ariaLabel="Hayvanın kaybolduğu yaklaşık bölgenin haritası"
    />
  );
}
