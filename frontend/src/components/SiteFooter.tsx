import Link from "next/link";
import { Heart, PawPrint } from "lucide-react";

const linkClass = "rounded text-stone-700 underline-offset-4 hover:text-stone-900 hover:underline";

export function SiteFooter() {
  return (
    <footer className="mt-16 border-t border-stone-200 bg-white">
      <div className="mx-auto grid max-w-6xl gap-8 px-4 py-10 sm:grid-cols-3 sm:px-6">
        <div>
          <p className="flex items-center gap-2 font-extrabold text-stone-900">
            <PawPrint aria-hidden className="size-5 text-amber-700" /> Pati İz
          </p>
          <p className="mt-2 max-w-xs text-sm text-stone-600">
            Kaybolan kedi ve köpekleri mahalle dayanışmasıyla evlerine kavuşturmak için.
          </p>
        </div>
        <nav aria-label="Alt menü">
          <h2 className="text-sm font-bold text-stone-900">Hızlı erişim</h2>
          <ul className="mt-3 flex flex-col gap-2 text-sm">
            <li><Link href="/kayiplar" className={linkClass}>Kayıp ilanları</Link></li>
            <li><Link href="/gordum" className={linkClass}>Bir hayvan gördüm</Link></li>
            <li><Link href="/panel/vakalar/yeni" className={linkClass}>Kayıp ilanı aç</Link></li>
          </ul>
        </nav>
        <div>
          <h2 className="text-sm font-bold text-stone-900">Bilgi</h2>
          <ul className="mt-3 flex flex-col gap-2 text-sm">
            <li><Link href="/aydinlatma" className={linkClass}>KVKK Aydınlatma Metni</Link></li>
            <li className="text-stone-600">Harita verisi © OpenStreetMap katkıda bulunanlar</li>
          </ul>
        </div>
      </div>
      <p className="border-t border-stone-100 py-4 text-center text-xs text-stone-600">
        <Heart aria-hidden className="mr-1 inline size-3.5 text-red-700" />
        Ev adresiniz hiçbir zaman herkese açık gösterilmez.
      </p>
    </footer>
  );
}
