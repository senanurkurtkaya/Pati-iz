"use client";

import dynamic from "next/dynamic";
import type { LeafletMapProps } from "./LeafletMap";

/**
 * Leaflet yalnız tarayıcıda çalışır; harita ayrı bir parça olarak yüklenir.
 * Yüklenirken sayfanın ve formun geri kalanı kullanılabilir kalır.
 */
const LeafletMap = dynamic(() => import("./LeafletMap"), {
  ssr: false,
  loading: () => (
    <div className="flex h-full w-full items-center justify-center bg-stone-100 text-sm text-stone-500" role="status">
      Harita yükleniyor…
    </div>
  ),
});

export type { MapMarker } from "./LeafletMap";

export function Map({ className, ...props }: LeafletMapProps & { className?: string }) {
  return (
    <div className={className ?? "h-64 w-full overflow-hidden rounded-xl ring-1 ring-stone-200 sm:h-80"}>
      <LeafletMap {...props} />
    </div>
  );
}
