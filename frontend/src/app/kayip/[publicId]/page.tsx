import type { Metadata } from "next";
import { headers } from "next/headers";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { LocalTime } from "@/components/LocalTime";
import { Card, Spinner } from "@/components/ui";
import { CaseStatusBadge } from "@/features/cases/StatusBadge";
import { PublicCaseMap } from "@/features/cases/PublicCaseMap";
import { SightingForm } from "@/features/sightings/SightingForm";
import { speciesLabel } from "@/lib/format";
import { getPublicCase } from "@/lib/server-api";

/** Bağlantı önizlemesi (WhatsApp vb.) için mutlak adres. */
async function absoluteUrl(path: string): Promise<string> {
  const configured = process.env.PUBLIC_BASE_URL;
  if (configured) return new URL(path, configured).toString();
  const h = await headers();
  const host = h.get("x-forwarded-host") ?? h.get("host") ?? "localhost:3000";
  const proto = h.get("x-forwarded-proto") ?? "http";
  return `${proto}://${host}${path}`;
}

export async function generateMetadata({ params }: PageProps<"/kayip/[publicId]">): Promise<Metadata> {
  const { publicId } = await params;
  const item = await getPublicCase(publicId);
  if (!item) return { title: "İlan bulunamadı" };

  const found = item.status !== "Open";
  const title = found ? `${item.petName} — ilan kapandı` : `Kayıp ${speciesLabel[item.species].toLowerCase()}: ${item.petName}`;
  const description = found
    ? `${item.petName} için açılan ilan kapandı.`
    : `${item.areaName} civarında kayboldu. Gördüyseniz hesap açmadan haber verin.`;

  return {
    title,
    description,
    robots: { index: false, follow: false },
    openGraph: {
      title,
      description,
      type: "website",
      images: item.photoUrl ? [{ url: await absoluteUrl(item.photoUrl) }] : undefined,
    },
  };
}

export default function PublicCasePage({ params }: PageProps<"/kayip/[publicId]">) {
  return (
    <Suspense
      fallback={
        <div className="flex items-center gap-2 py-16 text-stone-500" role="status">
          <Spinner /> İlan yükleniyor…
        </div>
      }
    >
      <PublicCase params={params} />
    </Suspense>
  );
}

async function PublicCase({ params }: { params: PageProps<"/kayip/[publicId]">["params"] }) {
  const { publicId } = await params;
  const item = await getPublicCase(publicId);
  if (!item) notFound();

  const open = item.acceptsSightings;

  return (
    <div className="flex flex-col gap-4">
      {!open && (
        <div
          role="status"
          className={
            item.status === "Found"
              ? "rounded-2xl bg-emerald-600 p-4 text-white"
              : "rounded-2xl bg-stone-700 p-4 text-white"
          }
        >
          <p className="text-lg font-bold">
            {item.status === "Found" ? `🎉 ${item.petName} bulundu!` : "Bu ilan kapatıldı."}
          </p>
          <p className="text-sm opacity-90">
            {item.status === "Found" ? "Desteğiniz için teşekkürler. " : ""}Yeni ihbar alınmıyor.
            {item.closedAtUtc && (
              <>
                {" "}
                (<LocalTime value={item.closedAtUtc} />)
              </>
            )}
          </p>
        </div>
      )}

      <Card>
        {item.photoUrl && (
          // eslint-disable-next-line @next/next/no-img-element -- API'den akıtılan ilan fotoğrafı
          <img
            src={item.photoUrl}
            alt={`${item.petName} fotoğrafı`}
            className="mb-4 max-h-96 w-full rounded-xl bg-stone-100 object-contain"
          />
        )}
        <div className="flex flex-wrap items-center gap-2">
          <h1 className="text-3xl font-extrabold text-stone-900">{item.petName}</h1>
          <CaseStatusBadge status={item.status} />
        </div>
        <dl className="mt-3 grid grid-cols-1 gap-2 text-sm sm:grid-cols-3">
          <div>
            <dt className="text-stone-500">Tür</dt>
            <dd className="font-medium">{speciesLabel[item.species]}</dd>
          </div>
          <div>
            <dt className="text-stone-500">Kaybolduğu bölge</dt>
            <dd className="font-medium">{item.areaName}</dd>
          </div>
          <div>
            <dt className="text-stone-500">Son görülme</dt>
            <dd className="font-medium">
              <LocalTime value={item.lastSeenAtUtc} />
            </dd>
          </div>
        </dl>
        {item.description && <p className="mt-4 whitespace-pre-line text-stone-800">{item.description}</p>}
      </Card>

      <Card>
        <h2 className="text-lg font-semibold text-stone-900">Yaklaşık bölge</h2>
        <p className="mb-3 text-xs text-stone-500">
          Gizlilik için tam adres değil, yaklaşık {item.approximateRadiusMeters} m çevresindeki bölge gösterilir.
        </p>
        <PublicCaseMap center={item.approximateLocation} radiusMeters={item.approximateRadiusMeters} />
      </Card>

      {open && (
        <Card>
          <h2 className="mb-1 text-xl font-bold text-stone-900">Bu dostumuzu gördünüz mü?</h2>
          <SightingForm publicId={item.publicId} petName={item.petName} initialCenter={item.approximateLocation} />
        </Card>
      )}
    </div>
  );
}
