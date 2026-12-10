import type { Metadata } from "next";
import { connection } from "next/server";
import { Suspense } from "react";
import { Spinner } from "@/components/ui";
import { CandidateSearch } from "@/features/matching/CandidateSearch";

export const metadata: Metadata = {
  title: "Bir hayvan gördüm",
  description: "Gördüğünüz kedi veya köpek yakınlarda kayıp ilanı verilmiş bir hayvan olabilir mi? Hesap açmadan arayın.",
};

/** Form "şimdi" ile başlar; sayfa her istekte üretilir (önceden üretilen bir saat sabitlenmesin). */
async function SearchForm() {
  await connection();
  return <CandidateSearch />;
}

export default function SightingSearchPage() {
  return (
    <Suspense
      fallback={
        <div className="flex items-center gap-2 py-16 text-stone-600" role="status">
          <Spinner /> Yükleniyor…
        </div>
      }
    >
      <SearchForm />
    </Suspense>
  );
}
