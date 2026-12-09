"use client";

import "leaflet/dist/leaflet.css";
import { useEffect } from "react";
import { Circle, CircleMarker, MapContainer, TileLayer, Tooltip, useMap, useMapEvents } from "react-leaflet";
import type { GeoPoint } from "@/lib/types";

export interface MapMarker {
  id: string;
  point: GeoPoint;
  label?: string;
  tone?: "primary" | "muted" | "highlight";
}

export interface LeafletMapProps {
  center: GeoPoint;
  zoom?: number;
  markers?: MapMarker[];
  circle?: { center: GeoPoint; radiusMeters: number };
  onPick?: (point: GeoPoint) => void;
  ariaLabel: string;
}

const toneColor = { primary: "#d97706", muted: "#78716c", highlight: "#059669" } as const;

function ClickHandler({ onPick }: { onPick: (point: GeoPoint) => void }) {
  useMapEvents({
    click(event) {
      onPick({ latitude: event.latlng.lat, longitude: event.latlng.lng });
    },
  });
  return null;
}

function Recenter({ center }: { center: GeoPoint }) {
  const map = useMap();
  useEffect(() => {
    map.setView([center.latitude, center.longitude], map.getZoom(), { animate: true });
  }, [map, center.latitude, center.longitude]);
  return null;
}

/**
 * Leaflet haritası. Tile sağlayıcısı OpenStreetMap; atıf metni harita köşesinde gösterilir.
 * Leaflet [enlem, boylam] sırası kullanır (API/PostGIS tarafındaki X=boylam, Y=enlem ile karıştırmayın).
 */
export default function LeafletMap({ center, zoom = 13, markers = [], circle, onPick, ariaLabel }: LeafletMapProps) {
  return (
    <div role="region" aria-label={ariaLabel} className="h-full w-full">
      <MapContainer
        center={[center.latitude, center.longitude]}
        zoom={zoom}
        scrollWheelZoom={false}
        className="h-full w-full"
      >
        <TileLayer
          url="https://tile.openstreetmap.org/{z}/{x}/{y}.png"
          attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> katkıda bulunanlar'
          maxZoom={19}
        />
        {circle && (
          <Circle
            center={[circle.center.latitude, circle.center.longitude]}
            radius={circle.radiusMeters}
            pathOptions={{ color: "#d97706", fillColor: "#f59e0b", fillOpacity: 0.15 }}
          />
        )}
        {markers.map((m) => (
          <CircleMarker
            key={m.id}
            center={[m.point.latitude, m.point.longitude]}
            radius={9}
            pathOptions={{ color: "#fff", weight: 2, fillColor: toneColor[m.tone ?? "primary"], fillOpacity: 1 }}
          >
            {m.label && <Tooltip>{m.label}</Tooltip>}
          </CircleMarker>
        ))}
        {onPick && <ClickHandler onPick={onPick} />}
        <Recenter center={center} />
      </MapContainer>
    </div>
  );
}
