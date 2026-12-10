import type { Metadata } from "next";
import { headers } from "next/headers";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { LocalTime } from "@/components/LocalTime";
import Link from "next/link";
import { Archive, ArrowLeft, Clock, Eye, MapPin, MapPinned, PartyPopper, PawPrint, Phone, Share2 } from "lucide-react";
import { Card, Loading, buttonClass, cx } from "@/components/ui";
import { ShareButtons } from "@/features/cases/ShareCase";
import { CaseStatusBadge } from "@/features/cases/StatusBadge";
import { PublicCaseMap } from "@/features/cases/PublicCaseMap";
import { ContactReveal } from "@/features/cases/ContactReveal";
import { ViewTracker } from "@/features/cases/ViewTracker";
import { ReportCase } from "@/features/moderation/ReportCase";
import { SightingForm } from "@/features/sightings/SightingForm";
import { formatCount, speciesLabel } from "@/lib/format";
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
  const title = found ? `${item.petName} — ilan yayında değil` : `Kayıp ${speciesLabel[item.species].toLowerCase()}: ${item.petName}`;
  const description = found
    ? `${item.petName} için açılan ilan artık yayında değil.`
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
      fallback={<Loading label="İlan yükleniyor…" />}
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
  const closedTitle =
    item.status === "Found" ? `🎉 ${item.petName} bulundu!`
      : item.status === "Archived" ? "Bu ilan uzun süredir güncellenmediği için arşivlendi."
        : "Bu ilan kapatıldı.";

  const species = speciesLabel[item.species];

  return (
    <div className={open ? "pb-24 lg:pb-0" : undefined}>
      <ViewTracker publicId={item.publicId} />

      <nav aria-label="Konum" className="mb-6 text-sm">
        <Link href="/kayiplar" className="inline-flex items-center gap-1 rounded-lg font-medium text-stone-700 hover:text-stone-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800">
          <ArrowLeft aria-hidden className="size-4" /> Kayıp ilanları
        </Link>
      </nav>

      {!open && (
        <div
          role="status"
          className={cx(
            "mb-6 flex items-start gap-4 rounded-3xl p-5 text-white sm:p-6",
            item.status === "Found" ? "bg-emerald-700" : "bg-stone-700",
          )}
        >
          {item.status === "Found" ? <PartyPopper aria-hidden className="size-7 shrink-0" /> : <Archive aria-hidden className="size-7 shrink-0" />}
          <div>
            <p className="text-lg font-bold">{closedTitle}</p>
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
        </div>
      )}

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_360px] lg:items-start lg:gap-8">
        <div className="flex min-w-0 flex-col gap-6">
          <article className="overflow-hidden rounded-3xl bg-white shadow-card ring-1 ring-stone-200/80">
            {item.photoUrl ? (
              // eslint-disable-next-line @next/next/no-img-element -- API'den akıtılan ilan fotoğrafı
              <img
                src={item.photoUrl}
                alt={`${item.petName} fotoğrafı`}
                className="max-h-[32rem] w-full bg-stone-100 object-contain"
              />
            ) : (
              <div aria-hidden className="flex aspect-[16/9] w-full items-center justify-center bg-gradient-to-br from-amber-50 to-orange-100 text-8xl">
                {item.species === "Cat" ? "🐈" : "🐕"}
              </div>
            )}
            <div className="p-5 sm:p-7">
              <div className="flex flex-wrap items-center gap-3">
                <h1 className="text-3xl font-extrabold tracking-tight text-stone-900 sm:text-4xl">{item.petName}</h1>
                <CaseStatusBadge status={item.status} />
              </div>
              <p className="mt-2 flex items-center gap-1.5 text-sm text-stone-600">
                <Eye aria-hidden className="size-4" /> {formatCount(item.viewCount)} kez görüntülendi
              </p>

              <dl className="mt-6 grid grid-cols-1 gap-3 sm:grid-cols-3">
                <Fact icon={<PawPrint className="size-5" />} label="Tür" value={species} />
                <Fact icon={<MapPin className="size-5" />} label="Kaybolduğu bölge" value={item.areaName} />
                <Fact icon={<Clock className="size-5" />} label="Son görülme" value={<LocalTime value={item.lastSeenAtUtc} />} />
              </dl>

              {item.description && (
                <div className="mt-6">
                  <h2 className="text-sm font-bold uppercase tracking-wide text-stone-600">Açıklama</h2>
                  <p className="mt-2 whitespace-pre-line text-base leading-relaxed text-stone-800">{item.description}</p>
                </div>
              )}
            </div>
          </article>

          <Card>
            <h2 className="flex items-center gap-2 text-lg font-bold text-stone-900">
              <MapPinned aria-hidden className="size-5 text-amber-700" /> Yaklaşık bölge
            </h2>
            <p className="mb-4 mt-1 text-sm text-stone-600">
              Gizlilik için tam adres değil, yaklaşık {item.approximateRadiusMeters} m çevresindeki bölge gösterilir.
            </p>
            <div className="overflow-hidden rounded-2xl">
              <PublicCaseMap center={item.approximateLocation} radiusMeters={item.approximateRadiusMeters} />
            </div>
          </Card>

          {open && (
            <Card className="scroll-mt-24 ring-2 ring-amber-300">
              <div id="ihbar" tabIndex={-1} className="focus:outline-none">
                <p className="text-sm font-semibold text-amber-800">Hesap gerekmez · 1 dakika</p>
                <h2 className="mb-1 mt-1 text-2xl font-extrabold tracking-tight text-stone-900">Nerede ve ne zaman gördünüz?</h2>
              </div>
              <SightingForm publicId={item.publicId} petName={item.petName} initialCenter={item.approximateLocation} />
            </Card>
          )}
        </div>

        <aside aria-label="İlan işlemleri" className="flex flex-col gap-4 lg:sticky lg:top-24">
          {open && (
            <div className="rounded-3xl bg-amber-700 p-6 text-white shadow-lift">
              <h2 className="text-xl font-bold">Bu dostumuzu gördünüz mü?</h2>
              <p className="mt-1 text-sm text-amber-50">
                Nerede ve ne zaman gördüğünüzü bildirin; sahibine hemen haber verelim.
              </p>
              <a href="#ihbar" className={buttonClass("light", "lg", "mt-4 w-full")}>
                <Eye aria-hidden className="size-5" /> Gördüm, haber ver
              </a>
            </div>
          )}

          {open && item.hasContact && (
            <Card className="p-5 sm:p-6">
              <h2 className="mb-3 flex items-center gap-2 text-lg font-bold text-stone-900">
                <Phone aria-hidden className="size-5 text-amber-700" /> Sahibine ulaşın
              </h2>
              <ContactReveal publicId={item.publicId} petName={item.petName} />
            </Card>
          )}

          {open && (
            <Card className="p-5 sm:p-6">
              <h2 className="mb-1 flex items-center gap-2 text-lg font-bold text-stone-900">
                <Share2 aria-hidden className="size-5 text-amber-700" /> Paylaşarak yardım edin
              </h2>
              <p className="mb-4 text-sm text-stone-600">Mahalle gruplarında paylaşılan ilanlar çok daha hızlı sonuç verir.</p>
              <ShareButtons publicId={item.publicId} petName={item.petName} />
            </Card>
          )}

          <div className="px-1">
            <ReportCase publicId={item.publicId} />
          </div>
        </aside>
      </div>

      {open && (
        <div className="fixed inset-x-0 bottom-0 z-30 border-t border-stone-200 bg-white/95 p-3 backdrop-blur lg:hidden">
          <a href="#ihbar" className={buttonClass("primary", "lg", "w-full")}>
            <Eye aria-hidden className="size-5" /> Gördüm, haber ver
          </a>
        </div>
      )}
    </div>
  );
}

function Fact({ icon, label, value }: { icon: React.ReactNode; label: string; value: React.ReactNode }) {
  // dt/dd doğrudan div'in çocuğu olmalı; ikon dt'nin içinde, soldaki boşluğa yerleştirilir.
  return (
    <div className="relative min-w-0 rounded-2xl bg-stone-50 py-3 pl-16 pr-3 ring-1 ring-stone-200/70">
      <dt className="text-xs font-medium text-stone-600">
        <span aria-hidden className="absolute left-3 top-1/2 flex size-10 -translate-y-1/2 items-center justify-center rounded-xl bg-white text-amber-800 shadow-xs">
          {icon}
        </span>
        {label}
      </dt>
      <dd className="truncate font-semibold text-stone-900">{value}</dd>
    </div>
  );
}
