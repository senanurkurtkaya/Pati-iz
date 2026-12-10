"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Alert, Card, Loading } from "@/components/ui";
import { ApiError, apiFetch } from "@/lib/api";
import { formatCount, type Dashboard } from "@/lib/types";

export default function DashboardPage() {
  const [data, setData] = useState<Dashboard | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    apiFetch<Dashboard>("/api/admin/dashboard")
      .then(setData)
      .catch((e) => setError(e instanceof ApiError ? e.message : "Özet yüklenemedi."));
  }, []);

  if (error) return <Alert>{error}</Alert>;
  if (!data) return <Loading />;

  const stats: Array<{ label: string; value: number; href?: string; highlight?: boolean }> = [
    { label: "Bekleyen bildirim", value: data.pendingReports, href: "/bildirimler", highlight: data.pendingReports > 0 },
    { label: "Yayındaki ilan", value: data.openCases, href: "/ilanlar?status=Open" },
    { label: "Arşivdeki ilan", value: data.archivedCases, href: "/ilanlar?status=Archived" },
    { label: "Kaldırılan ilan", value: data.removedCases, href: "/ilanlar?status=Removed" },
    { label: "Toplam görüntülenme", value: data.totalViews },
    { label: "Son 7 günde yeni ilan", value: data.casesLast7Days },
    { label: "Son 7 günde ihbar", value: data.sightingsLast7Days },
  ];

  return (
    <div className="flex flex-col gap-5">
      <h1 className="text-2xl font-bold text-stone-900">Özet</h1>
      <ul className="grid grid-cols-2 gap-3 md:grid-cols-4">
        {stats.map((s) => {
          const body = (
            <>
              <span className="text-sm text-stone-700">{s.label}</span>
              <span className={s.highlight ? "text-3xl font-bold text-red-800" : "text-3xl font-bold text-stone-900"}>
                {formatCount(s.value)}
              </span>
            </>
          );
          return (
            <li key={s.label}>
              {s.href ? (
                <Link href={s.href} className="flex h-full flex-col gap-1 rounded-xl bg-white p-4 shadow-sm ring-1 ring-stone-200 hover:ring-stone-500 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-700">
                  {body}
                </Link>
              ) : (
                <div className="flex h-full flex-col gap-1 rounded-xl bg-white p-4 shadow-sm ring-1 ring-stone-200">{body}</div>
              )}
            </li>
          );
        })}
      </ul>
      <Card>
        <h2 className="font-semibold text-stone-900">Moderasyon ilkeleri</h2>
        <ul className="mt-2 list-disc space-y-1 pl-5 text-sm text-stone-700">
          <li>Kaldırma gerekçesi ilan sahibine e-postayla gönderilir; nazik ve açık yazın.</li>
          <li>Emin değilseniz önce ilanın herkese açık sayfasını açıp fotoğraf ve açıklamayı kontrol edin.</li>
          <li>Kaldırılan ilan silinmez; gerekirse &quot;Geri al&quot; ile yeniden yayına alabilirsiniz.</li>
        </ul>
      </Card>
    </div>
  );
}
