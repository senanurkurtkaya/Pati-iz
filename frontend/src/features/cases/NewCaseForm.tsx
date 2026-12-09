"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { LocationPicker } from "@/components/map/LocationPicker";
import { PhotoInput } from "@/components/PhotoInput";
import { Alert, Button, Card, Field, TextArea, TextInput } from "@/components/ui";
import { ApiError, postForm } from "@/lib/api";
import { localInputToUtcIso, nowAsLocalInput } from "@/lib/format";
import type { GeoPoint, OwnerCase, Species } from "@/lib/types";

export function NewCaseForm() {
  const router = useRouter();
  const [petName, setPetName] = useState("");
  const [species, setSpecies] = useState<Species>("Cat");
  const [description, setDescription] = useState("");
  const [lastSeenAt, setLastSeenAt] = useState(nowAsLocalInput);
  const [areaName, setAreaName] = useState("");
  const [location, setLocation] = useState<GeoPoint | null>(null);
  const [photo, setPhoto] = useState<File | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setFieldErrors({});

    if (!location) {
      setFieldErrors({ location: "Haritaya dokunarak son görüldüğü yeri seçin." });
      setError("Lütfen işaretli alanları düzeltin.");
      return;
    }

    const form = new FormData();
    form.set("petName", petName);
    form.set("species", species);
    if (description.trim()) form.set("description", description);
    form.set("lastSeenAt", localInputToUtcIso(lastSeenAt));
    form.set("latitude", String(location.latitude));
    form.set("longitude", String(location.longitude));
    form.set("areaName", areaName);
    if (photo) form.set("photo", photo);

    setBusy(true);
    try {
      const created = await postForm<OwnerCase>("/api/cases", form);
      router.push(`/panel/vakalar/${created.id}?yeni=1`);
    } catch (e) {
      if (e instanceof ApiError) {
        const errors = e.fieldErrors;
        if (e.code === "invalid_image" || e.status === 413) errors.photo = e.message;
        setFieldErrors(errors);
        setError(e.message);
      } else {
        setError("Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.");
      }
      setBusy(false);
    }
  }

  return (
    <Card>
      <h1 className="text-2xl font-bold text-stone-900">Kayıp ilanı aç</h1>
      <p className="mt-1 text-sm text-stone-600">
        Bilgileri doldurun, ardından bağlantıyı WhatsApp ile paylaşın. Herkese açık sayfada ev adresiniz değil,
        yalnızca semt/mahalle ve yaklaşık bölge görünür.
      </p>

      <form onSubmit={onSubmit} className="mt-6 flex flex-col gap-5" noValidate>
        {error && <Alert>{error}</Alert>}

        <Field label="Hayvanın adı" htmlFor="petName" error={fieldErrors.petname}>
          <TextInput id="petName" required maxLength={60} value={petName} onChange={(e) => setPetName(e.target.value)} />
        </Field>

        <fieldset className="flex flex-col gap-2">
          <legend className="text-sm font-medium text-stone-800">Türü</legend>
          <div className="grid grid-cols-2 gap-2">
            {(["Cat", "Dog"] as const).map((value) => (
              <label
                key={value}
                className="flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-xl border border-stone-300 bg-white px-3 text-sm font-medium has-checked:border-amber-500 has-checked:bg-amber-50"
              >
                <input
                  type="radio"
                  name="species"
                  value={value}
                  checked={species === value}
                  onChange={() => setSpecies(value)}
                  className="accent-amber-600"
                />
                {value === "Cat" ? "🐈 Kedi" : "🐕 Köpek"}
              </label>
            ))}
          </div>
        </fieldset>

        <Field label="Açıklama" htmlFor="description" hint="Renk, tasma, ayırt edici işaretler, huyu…" error={fieldErrors.description}>
          <TextArea id="description" maxLength={1000} value={description} onChange={(e) => setDescription(e.target.value)} />
        </Field>

        <Field label="Son görülme zamanı" htmlFor="lastSeenAt" hint="Kendi saatinize göre girin." error={fieldErrors.lastseenat}>
          <TextInput
            id="lastSeenAt"
            type="datetime-local"
            required
            max={nowAsLocalInput()}
            value={lastSeenAt}
            onChange={(e) => setLastSeenAt(e.target.value)}
          />
        </Field>

        <Field
          label="Semt / mahalle"
          htmlFor="areaName"
          hint="Herkese açık sayfada görünür. Örn. Kadıköy, Moda. Ev adresi yazmayın."
          error={fieldErrors.areaname}
        >
          <TextInput id="areaName" required maxLength={120} value={areaName} onChange={(e) => setAreaName(e.target.value)} />
        </Field>

        <LocationPicker
          id="location"
          label="Son görüldüğü yer"
          help="Haritaya dokunarak yaklaşık konumu seçin. Tam nokta yalnızca size görünür; ilanda yaklaşık bölge gösterilir."
          value={location}
          onChange={setLocation}
          error={fieldErrors.location ?? fieldErrors.latitude ?? fieldErrors.longitude}
        />

        <PhotoInput id="photo" label="İlan fotoğrafı (isteğe bağlı)" file={photo} onChange={setPhoto} serverError={fieldErrors.photo} />

        <Button type="submit" busy={busy}>
          {busy ? "Kaydediliyor…" : "İlanı yayınla"}
        </Button>
      </form>
    </Card>
  );
}
