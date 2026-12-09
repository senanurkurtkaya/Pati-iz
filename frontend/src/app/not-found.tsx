import Link from "next/link";

export default function NotFound() {
  return (
    <div className="flex flex-col items-center gap-3 py-16 text-center">
      <p className="text-5xl" aria-hidden>
        🐾
      </p>
      <h1 className="text-2xl font-bold text-stone-900">Sayfa bulunamadı</h1>
      <p className="text-stone-600">Bağlantı hatalı olabilir ya da ilan kaldırılmış olabilir.</p>
      <Link href="/" className="font-semibold text-amber-700 underline">
        Ana sayfaya dön
      </Link>
    </div>
  );
}
