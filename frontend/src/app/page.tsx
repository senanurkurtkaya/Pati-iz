import Link from "next/link";
import {
  ArrowRight,
  BellRing,
  Eye,
  EyeOff,
  FilePlus2,
  Heart,
  MapPinned,
  PartyPopper,
  PawPrint,
  Search,
  Share2,
  ShieldCheck,
  Timer,
} from "lucide-react";
import { AccountDeletedNotice } from "@/features/account/AccountDeletedNotice";
import { RecentLostPets } from "@/features/cases/RecentLostPets";

const steps = [
  { icon: FilePlus2, title: "İlan açın", text: "Son görülme zamanı, yaklaşık konum ve bir fotoğrafla birkaç dakikada." },
  { icon: Share2, title: "WhatsApp'ta paylaşın", text: "Telefonda açılan bağlantıyı mahalle gruplarına ve komşulara gönderin." },
  { icon: BellRing, title: "İhbarları alın", text: "Görenler hesap açmadan konum ve fotoğraf bırakır; size e-postayla haber veririz." },
  { icon: PartyPopper, title: "Kavuşunca kapatın", text: "İlan \"Bulundu\" olarak görünür ve yeni ihbar almaz." },
];

const promises = [
  { icon: ShieldCheck, title: "Adresiniz görünmez", text: "Herkese açık sayfada yalnız semt ve yaklaşık bölge yer alır." },
  { icon: EyeOff, title: "İhbarlar size özel", text: "İhbarın tam konumu ve fotoğrafını yalnız ilan sahibi görür." },
  { icon: Timer, title: "Veriler kendiliğinden silinir", text: "İletişim bilgileri ilan kapandıktan 30 gün sonra silinir." },
];

const pathCard =
  "group flex items-start gap-4 rounded-3xl p-5 transition duration-200 hover:-translate-y-0.5 " +
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-800 sm:p-6";

export default function HomePage() {
  return (
    <div className="flex flex-col gap-16 sm:gap-20">
      <AccountDeletedNotice />

      <section className="relative overflow-hidden rounded-[2rem] bg-gradient-to-br from-amber-100 via-orange-50 to-white px-5 py-10 ring-1 ring-amber-200/70 sm:px-10 sm:py-14 lg:px-14">
        <PawPrint aria-hidden className="pointer-events-none absolute -right-10 -top-10 size-64 rotate-12 text-amber-300/30" />
        <PawPrint aria-hidden className="pointer-events-none absolute -bottom-12 right-40 size-40 -rotate-12 text-orange-300/25" />

        <div className="relative max-w-2xl">
          <p className="inline-flex items-center gap-2 rounded-full bg-white/80 px-3 py-1 text-sm font-semibold text-amber-900 shadow-sm ring-1 ring-amber-200">
            <Heart aria-hidden className="size-4 text-red-700" /> Mahalle dayanışmasıyla
          </p>
          <h1 className="mt-5 text-4xl font-extrabold leading-[1.1] tracking-tight text-stone-900 sm:text-5xl lg:text-6xl">
            Kaybolan dostunuzu <span className="text-amber-800">birlikte</span> arayalım.
          </h1>
          <p className="mt-5 max-w-xl text-lg text-stone-700">
            İlan açın, bağlantıyı paylaşın. Onu gören herkes hesap açmadan nerede ve ne zaman gördüğünü size bildirebilir.
          </p>
        </div>

        <div className="relative mt-10 grid gap-4 md:grid-cols-2">
          <Link href="/panel/vakalar/yeni" className={`${pathCard} bg-amber-700 text-white shadow-lift hover:bg-amber-800`}>
            <span aria-hidden className="flex size-12 shrink-0 items-center justify-center rounded-2xl bg-white/15">
              <Search className="size-6" />
            </span>
            <span className="flex-1">
              <span className="block text-xl font-bold">Hayvanım kayboldu</span>
              <span className="mt-1 block text-sm text-amber-50">Ücretsiz kayıp ilanı açın ve ihbar almaya başlayın.</span>
            </span>
            <ArrowRight aria-hidden className="mt-1 size-5 shrink-0 transition group-hover:translate-x-1" />
          </Link>
          <Link href="/gordum" className={`${pathCard} bg-white text-stone-900 shadow-card ring-1 ring-stone-200 hover:shadow-lift`}>
            <span aria-hidden className="flex size-12 shrink-0 items-center justify-center rounded-2xl bg-amber-100 text-amber-800">
              <Eye className="size-6" />
            </span>
            <span className="flex-1">
              <span className="block text-xl font-bold">Bir hayvan gördüm</span>
              <span className="mt-1 block text-sm text-stone-600">Gördüğünüz yere yakın kayıp ilanlarını hesap açmadan bulun.</span>
            </span>
            <ArrowRight aria-hidden className="mt-1 size-5 shrink-0 text-amber-800 transition group-hover:translate-x-1" />
          </Link>
        </div>

        <p className="relative mt-6 flex items-center gap-2 text-sm text-stone-700">
          <MapPinned aria-hidden className="size-4 text-amber-800" />
          Çevrenizdeki ilanlara göz atın:{" "}
          <Link href="/kayiplar" className="font-semibold text-amber-900 underline underline-offset-4 hover:text-amber-950">
            Kayıp ilanları
          </Link>
        </p>
      </section>

      <RecentLostPets />

      <section aria-labelledby="how">
        <h2 id="how" className="text-2xl font-extrabold tracking-tight text-stone-900">Nasıl çalışır?</h2>
        <ol className="mt-6 grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
          {steps.map(({ icon: Icon, title, text }, i) => (
            <li key={title} className="relative rounded-3xl bg-white p-6 shadow-card ring-1 ring-stone-200/80">
              <span aria-hidden className="flex size-12 items-center justify-center rounded-2xl bg-amber-100 text-amber-800">
                <Icon className="size-6" />
              </span>
              <span aria-hidden className="absolute right-6 top-6 text-3xl font-extrabold text-stone-200">{i + 1}</span>
              <h3 className="mt-4 text-lg font-bold text-stone-900">{title}</h3>
              <p className="mt-1 text-sm text-stone-600">{text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section aria-labelledby="privacy" className="rounded-[2rem] bg-stone-900 px-5 py-10 text-white sm:px-10">
        <h2 id="privacy" className="text-2xl font-extrabold tracking-tight">Gizliliğiniz önce gelir</h2>
        <ul className="mt-6 grid gap-6 sm:grid-cols-3">
          {promises.map(({ icon: Icon, title, text }) => (
            <li key={title} className="flex gap-4">
              <span aria-hidden className="flex size-11 shrink-0 items-center justify-center rounded-2xl bg-white/10 text-amber-300">
                <Icon className="size-5" />
              </span>
              <div>
                <h3 className="font-bold">{title}</h3>
                <p className="mt-1 text-sm text-stone-300">{text}</p>
              </div>
            </li>
          ))}
        </ul>
        <Link href="/aydinlatma" className="mt-8 inline-flex items-center gap-1 text-sm font-semibold text-amber-300 underline underline-offset-4 hover:text-amber-200">
          Aydınlatma metnini okuyun <ArrowRight aria-hidden className="size-4" />
        </Link>
      </section>
    </div>
  );
}
