"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { LocationPicker } from "@/components/map/LocationPicker";
import { Alert, Button, Card, Field, TextInput, PageHeader } from "@/components/ui";
import { ApiError, apiFetch } from "@/lib/api";
import { formatLocalDateTime, localInputToUtcIso, nowAsLocalInput, speciesLabel } from "@/lib/format";
import type { CandidateCase, GeoPoint, Species } from "@/lib/types";

const RADII_KM = [2, 5, 10, 20] as const;

function hoursText(hours: number): string {
  const abs = Math.abs(hours);
  const amount = abs < 48 ? `${abs} saat` : `${Math.round(abs / 24)} gün`;
  return hours >= 0 ? `kaybolduktan ${amount} sonra` : `kaybolmadan ${amount} önce`;
}

/**
 * Hesap gerektirmeyen arama: gördüğünüz yer ve zamana göre yakındaki açık kayıp ilanları, mesafe ve
 * zaman yakınlığıyla sıralanır. Sonuçta ilanın tam konumu yoktur; ihbar ilan sayfasından bırakılır.
 */
export function CandidateSearch() {
  const [location, setLocation] = useState<GeoPoint | null>(null);
  const [species, setSpecies] = useState<Species | "">("");
  const [seenAt, setSeenAt] = useState(nowAsLocalInput);
  const [radiusKm, setRadiusKm] = useState<number>(5);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [results, setResults] = useState<CandidateCase[] | null>(null);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    if (!location) {
      setError("Haritadan hayvanı gördüğünüz yeri seçin.");
      return;
    }
    const query = new URLSearchParams({
      latitude: String(location.latitude),
      longitude: String(location.longitude),
      seenAt: localInputToUtcIso(seenAt),
      radiusKm: String(radiusKm),
    });
    if (species) query.set("species", species);

    setBusy(true);
    try {
      setResults(await apiFetch<CandidateCase[]>(`/api/public/candidate-cases?${query}`));
    } catch (e) {
      setError(
        e instanceof ApiError
          ? e.status === 429
            ? "Çok fazla arama yaptınız. Lütfen bir dakika sonra tekrar deneyin."
            : e.message
          : "Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.",
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <PageHeader eyebrow="Hesap gerekmez" title="Bir hayvan gördüm" />
      <Card>
        <p className="text-base text-stone-700">
          Sahipli görünen, kaybolmuş olabilecek bir kedi veya köpek mi gördünüz? Nerede ve ne zaman gördüğünüzü
          seçin; yakında kayıp ilanı verilmiş hayvanları gösterelim. Hesap açmanız gerekmez.
        </p>

        <form onSubmit={onSubmit} className="mt-4 flex flex-col gap-4" noValidate>
          {error && <Alert>{error}</Alert>}

          <LocationPicker
            id="location"
            label="Nerede gördünüz?"
            help="Haritaya dokunarak seçin ya da bulunduğunuz konumu kullanın. Konumunuz kaydedilmez."
            value={location}
            onChange={setLocation}
          />

          <Field label="Ne zaman gördünüz?" htmlFor="seenAt">
            <TextInput
              id="seenAt"
              type="datetime-local"
              required
              max={nowAsLocalInput()}
              value={seenAt}
              onChange={(e) => setSeenAt(e.target.value)}
            />
          </Field>

          <fieldset className="flex flex-col gap-2">
            <legend className="text-sm font-medium text-stone-800">Türü</legend>
            <div className="grid grid-cols-3 gap-2">
              {(["", "Cat", "Dog"] as const).map((value) => (
                <label
                  key={value || "all"}
                  className="flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-2xl border-2 border-stone-300 bg-white px-3 text-sm font-semibold text-stone-800 transition hover:border-stone-400 has-checked:border-amber-700 has-checked:bg-amber-50 has-checked:text-amber-950"
                >
                  <input
                    type="radio"
                    name="species"
                    value={value}
                    checked={species === value}
                    onChange={() => setSpecies(value)}
                    className="accent-amber-700"
                  />
                  {value === "" ? "Hepsi" : value === "Cat" ? "🐈 Kedi" : "🐕 Köpek"}
                </label>
              ))}
            </div>
          </fieldset>

          <Field label="Arama yarıçapı" htmlFor="radius">
            <select
              id="radius"
              value={radiusKm}
              onChange={(e) => setRadiusKm(Number(e.target.value))}
              className="min-h-11 rounded-xl border border-stone-500 bg-white px-3 text-base focus:border-amber-700 focus:outline-none focus:ring-4 focus:ring-amber-600/25"
            >
              {RADII_KM.map((km) => (
                <option key={km} value={km}>
                  {km} km
                </option>
              ))}
            </select>
          </Field>

          <Button type="submit" busy={busy}>
            Yakındaki kayıp ilanlarını göster
          </Button>
        </form>
      </Card>

      {results && (
        <section aria-labelledby="results" aria-live="polite" className="flex flex-col gap-3">
          <h2 id="results" className="text-lg font-semibold text-stone-900">
            {results.length === 0 ? "Yakında açık kayıp ilanı bulunamadı" : `${results.length} olası eşleşme`}
          </h2>
          {results.length === 0 ? (
            <p className="text-sm text-stone-600">
              Yarıçapı büyütmeyi veya türü &quot;Hepsi&quot; seçmeyi deneyin. Hayvan sahipli görünüyorsa yerel
              barınak ve veteriner kliniklerine de haber verebilirsiniz.
            </p>
          ) : (
            <ul className="flex flex-col gap-2">
              {results.map((c) => (
                <li key={c.publicId}>
                  <Link
                    href={`/kayip/${c.publicId}`}
                    className="flex items-center gap-3 rounded-2xl border border-stone-200 bg-white p-3 shadow-sm hover:border-amber-400"
                  >
                    {c.photoUrl ? (
                      // eslint-disable-next-line @next/next/no-img-element -- API proxy'sinden gelen küçük görsel
                      <img src={c.photoUrl} alt="" className="size-16 shrink-0 rounded-xl object-cover" />
                    ) : (
                      <span aria-hidden className="flex size-16 shrink-0 items-center justify-center rounded-xl bg-stone-100 text-2xl">
                        {c.species === "Cat" ? "🐈" : "🐕"}
                      </span>
                    )}
                    <span className="flex min-w-0 flex-col">
                      <span className="font-semibold text-stone-900">
                        {c.petName} <span className="font-normal text-stone-600">· {speciesLabel[c.species]}</span>
                      </span>
                      <span className="truncate text-sm text-stone-600">
                        {c.areaName} · yaklaşık {c.approximateDistanceKm.toLocaleString("tr-TR")} km
                      </span>
                      <span className="text-xs text-stone-600">
                        Son görülme {formatLocalDateTime(c.lastSeenAtUtc)} ({hoursText(c.hoursApart)})
                      </span>
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
          {results.length > 0 && (
            <p className="text-xs text-stone-600">
              Benzer görünüyorsa ilanı açıp &quot;Gördüm&quot; bildirimi bırakın; ilan sahibine iletilir.
            </p>
          )}
        </section>
      )}
    </div>
  );
}
