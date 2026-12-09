import Link from "next/link";

const steps = [
  { title: "İlan açın", text: "Son görülme zamanı, yaklaşık konum ve bir fotoğrafla birkaç dakikada." },
  { title: "WhatsApp'ta paylaşın", text: "Telefonda açılan bağlantıyı mahalle gruplarına ve komşulara gönderin." },
  { title: "İhbarları inceleyin", text: "Görenler hesap açmadan konum ve fotoğraf bırakır; panelinizde değerlendirirsiniz." },
  { title: "Bulununca kapatın", text: "İlan 'Bulundu' olarak görünür ve yeni ihbar almaz." },
];

export default function HomePage() {
  return (
    <div className="flex flex-col gap-8">
      <section className="rounded-3xl bg-gradient-to-br from-amber-500 to-orange-600 p-6 text-white shadow-sm sm:p-10">
        <p className="text-sm font-semibold tracking-wide uppercase opacity-90">Pati İz</p>
        <h1 className="mt-2 text-3xl leading-tight font-extrabold sm:text-4xl">
          Kaybolan dostunuzu birlikte arayalım.
        </h1>
        <p className="mt-3 max-w-prose text-base opacity-95">
          Kayıp kedi veya köpeğiniz için ilan açın, bağlantıyı paylaşın. Onu gören herkes hesap açmadan nerede ve ne
          zaman gördüğünü size bildirebilir.
        </p>
        <div className="mt-6 flex flex-col gap-3 sm:flex-row">
          <Link
            href="/panel/vakalar/yeni"
            className="inline-flex min-h-12 items-center justify-center rounded-xl bg-white px-5 text-base font-bold text-amber-800 shadow hover:bg-amber-50"
          >
            Kayıp ilanı oluştur
          </Link>
          <Link
            href="/panel/vakalar"
            className="inline-flex min-h-12 items-center justify-center rounded-xl px-5 text-base font-semibold text-white ring-1 ring-white/70 hover:bg-white/10"
          >
            İlanlarım
          </Link>
        </div>
      </section>

      <section aria-labelledby="how">
        <h2 id="how" className="text-xl font-bold text-stone-900">
          Nasıl çalışır?
        </h2>
        <ol className="mt-4 grid gap-3 sm:grid-cols-2">
          {steps.map((step, i) => (
            <li key={step.title} className="flex gap-3 rounded-2xl bg-white p-4 shadow-sm ring-1 ring-stone-200">
              <span className="flex size-8 shrink-0 items-center justify-center rounded-full bg-amber-100 font-bold text-amber-800">
                {i + 1}
              </span>
              <div>
                <h3 className="font-semibold text-stone-900">{step.title}</h3>
                <p className="text-sm text-stone-600">{step.text}</p>
              </div>
            </li>
          ))}
        </ol>
      </section>

      <p className="text-sm text-stone-500">
        Gizlilik: Herkese açık ilan sayfasında ev adresiniz değil, semt/mahalle ve yaklaşık bölge görünür. İhbarların
        tam konumu ve fotoğrafları yalnızca ilan sahibine gösterilir.
      </p>
    </div>
  );
}
