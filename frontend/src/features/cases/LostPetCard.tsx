import Link from "next/link";
import { Clock, Eye, MapPin } from "lucide-react";
import { formatCount, formatLocalDateTime, formatRelative, speciesLabel } from "@/lib/format";
import type { PublicCaseCard } from "@/lib/types";

/** Kayıp ilan kartı (liste ve ana sayfa). Yalnız istemcide çizilir: göreli zaman tarayıcı saatine göre. */
export function LostPetCard({ item }: { item: PublicCaseCard }) {
  const species = speciesLabel[item.species];
  return (
    <Link
      href={`/kayip/${item.publicId}`}
      className="group flex h-full flex-col overflow-hidden rounded-3xl bg-white shadow-card ring-1 ring-stone-200/80 transition duration-200 hover:-translate-y-1 hover:shadow-lift focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800"
    >
      <div className="relative overflow-hidden bg-stone-100">
        {item.photoUrl ? (
          // eslint-disable-next-line @next/next/no-img-element -- API proxy'sinden akıtılan görsel
          <img
            src={item.photoUrl}
            alt={`${item.petName} adlı kayıp ${species.toLowerCase()}`}
            loading="lazy"
            className="aspect-[4/3] w-full object-cover transition duration-300 group-hover:scale-105"
          />
        ) : (
          <div aria-hidden className="flex aspect-[4/3] w-full items-center justify-center bg-gradient-to-br from-amber-50 to-orange-100 text-6xl">
            {item.species === "Cat" ? "🐈" : "🐕"}
          </div>
        )}
        <span className="absolute left-3 top-3 rounded-full bg-white/95 px-2.5 py-1 text-xs font-bold text-stone-900 shadow-sm">
          {species}
        </span>
      </div>
      <div className="flex flex-1 flex-col gap-2 p-4">
        <p className="text-lg font-bold leading-tight text-stone-900 group-hover:text-amber-800">{item.petName}</p>
        <p className="flex items-center gap-1.5 text-sm font-medium text-stone-700">
          <MapPin aria-hidden className="size-4 shrink-0 text-amber-700" />
          <span className="sr-only">Son görüldüğü yer: </span>
          <span className="truncate">{item.areaName}</span>
        </p>
        <p className="flex items-center gap-1.5 text-sm text-stone-600">
          <Clock aria-hidden className="size-4 shrink-0" />
          <span>
            <span className="sr-only">Son görülme: </span>
            <time dateTime={item.lastSeenAtUtc} title={formatLocalDateTime(item.lastSeenAtUtc)}>
              {formatRelative(item.lastSeenAtUtc)}
            </time>
          </span>
        </p>
        <p className="mt-auto flex items-center gap-1.5 border-t border-stone-100 pt-3 text-xs text-stone-600">
          <Eye aria-hidden className="size-3.5" /> {formatCount(item.viewCount)} görüntülenme
        </p>
      </div>
    </Link>
  );
}

/** Kart yerine gösterilen iskelet (yükleniyor). */
export function LostPetCardSkeleton() {
  return (
    <div aria-hidden className="overflow-hidden rounded-3xl bg-white ring-1 ring-stone-200/80">
      <div className="aspect-[4/3] w-full animate-pulse bg-stone-200/70" />
      <div className="flex flex-col gap-2 p-4">
        <div className="h-5 w-2/3 animate-pulse rounded-lg bg-stone-200/70" />
        <div className="h-4 w-1/2 animate-pulse rounded-lg bg-stone-200/60" />
        <div className="h-4 w-1/3 animate-pulse rounded-lg bg-stone-200/60" />
      </div>
    </div>
  );
}
