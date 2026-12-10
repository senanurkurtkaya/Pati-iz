"use client";

import { useEffect, useState } from "react";
import { ArrowRight } from "lucide-react";
import { ButtonLink } from "@/components/ui";
import { apiFetch } from "@/lib/api";
import type { PublicCaseCard, PublicCaseList } from "@/lib/types";
import { LostPetCard, LostPetCardSkeleton } from "./LostPetCard";

/** Ana sayfadaki "son kayıp ilanları" şeridi; hata olursa sessizce gizlenir. */
export function RecentLostPets() {
  const [items, setItems] = useState<PublicCaseCard[] | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let cancelled = false;
    apiFetch<PublicCaseList>("/api/public/cases?pageSize=4")
      .then((page) => !cancelled && setItems(page.items))
      .catch(() => !cancelled && setFailed(true));
    return () => {
      cancelled = true;
    };
  }, []);

  if (failed || items?.length === 0) return null;

  return (
    <section aria-labelledby="recent" className="flex flex-col gap-5">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h2 id="recent" className="text-2xl font-extrabold tracking-tight text-stone-900">Yeni kayıp ilanları</h2>
          <p className="mt-1 text-stone-600">Bu dostlardan birini gördüyseniz kartına dokunup haber verin.</p>
        </div>
        <ButtonLink href="/kayiplar" variant="secondary">
          Tümünü gör <ArrowRight aria-hidden className="size-4" />
        </ButtonLink>
      </div>
      <ul className="grid grid-cols-1 gap-5 min-[480px]:grid-cols-2 lg:grid-cols-4" aria-busy={items === null}>
        {items === null
          ? Array.from({ length: 4 }, (_, i) => <li key={i}><LostPetCardSkeleton /></li>)
          : items.map((item) => <li key={item.publicId}><LostPetCard item={item} /></li>)}
      </ul>
    </section>
  );
}
