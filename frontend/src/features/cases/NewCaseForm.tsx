"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { LocationPicker } from "@/components/map/LocationPicker";
import { PhotoInput } from "@/components/PhotoInput";
import { Alert, Button, Card, Field, FormSection, PageHeader, TextArea, TextInput, focusFirstInvalid } from "@/components/ui";
import { ApiError, postForm } from "@/lib/api";
import { localInputToUtcIso, nowAsLocalInput } from "@/lib/format";
import type { GeoPoint, OwnerCase, Species } from "@/lib/types";
import { ContactFields, contactFieldError, emptyContact, type ContactValue } from "./ContactFields";

export function NewCaseForm() {
  const router = useRouter();
  const [petName, setPetName] = useState("");
  const [species, setSpecies] = useState<Species>("Cat");
  const [description, setDescription] = useState("");
  const [lastSeenAt, setLastSeenAt] = useState(nowAsLocalInput);
  const [areaName, setAreaName] = useState("");
  const [location, setLocation] = useState<GeoPoint | null>(null);
  const [photo, setPhoto] = useState<File | null>(null);
  const [contact, setContact] = useState<ContactValue>(emptyContact);
  const [listedPublicly, setListedPublicly] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const formElement = event.currentTarget as HTMLFormElement;
    setError(null);
    setFieldErrors({});

    const clientErrors: Record<string, string> = {};
    if (!petName.trim()) clientErrors.petname = "Hayvanın adını yazın.";
    if (!lastSeenAt) clientErrors.lastseenat = "Son görülme zamanını girin.";
    if (!areaName.trim()) clientErrors.areaname = "Semt veya mahalle adını yazın.";
    if (!location) clientErrors.location = "Haritaya dokunarak son görüldüğü yeri seçin.";
    if ((contact.phone.trim() || contact.email.trim()) && !contact.consent)
      clientErrors.contactconsent = "İletişim bilgilerinizin ilanda gösterilmesi için açık rıza kutusunu işaretleyin.";
    if (!location || Object.keys(clientErrors).length > 0) {
      setFieldErrors(clientErrors);
      setError("Lütfen işaretli alanları düzeltin.");
      focusFirstInvalid(event.currentTarget as HTMLFormElement);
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
    form.set("listedPublicly", String(listedPublicly));
    if (contact.phone.trim()) form.set("contactPhone", contact.phone);
    if (contact.email.trim()) form.set("contactEmail", contact.email);
    form.set("contactConsent", String(contact.consent));

    setBusy(true);
    try {
      const created = await postForm<OwnerCase>("/api/cases", form);
      router.push(`/panel/vakalar/${created.id}?yeni=1`);
    } catch (e) {
      if (e instanceof ApiError) {
        const errors = { ...e.fieldErrors, ...contactFieldError(e.code, e.message) };
        if (e.code === "invalid_image" || e.status === 413) errors.photo = e.message;
        setFieldErrors(errors);
        setError(e.message);
        focusFirstInvalid(formElement);
      } else {
        setError("Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.");
      }
      setBusy(false);
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        eyebrow="Ücretsiz · birkaç dakika"
        title="Kayıp ilanı aç"
        description="Bilgileri doldurun, ardından bağlantıyı WhatsApp ile paylaşın. Herkese açık sayfada ev adresiniz değil, yalnızca semt/mahalle ve yaklaşık bölge görünür."
      />
      <Card>
        <form onSubmit={onSubmit} className="flex flex-col gap-7" noValidate>
          {error && <Alert>{error}</Alert>}

          <FormSection step={1} title="Dostunuz" description="Onu tanımaya yardımcı olacak bilgiler.">
            <Field label="Hayvanın adı" htmlFor="petName" error={fieldErrors.petname}>
              <TextInput id="petName" required maxLength={60} value={petName} onChange={(e) => setPetName(e.target.value)} />
            </Field>

            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-semibold text-stone-800">Türü</legend>
              <div className="grid grid-cols-2 gap-3">
                {(["Cat", "Dog"] as const).map((value) => (
                  <label
                    key={value}
                    className="flex min-h-16 cursor-pointer items-center justify-center gap-3 rounded-2xl border-2 border-stone-300 bg-white px-3 text-base font-semibold text-stone-800 transition hover:border-stone-400 has-checked:border-amber-700 has-checked:bg-amber-50 has-checked:text-amber-950 has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-amber-800"
                  >
                    <input
                      type="radio"
                      name="species"
                      value={value}
                      checked={species === value}
                      onChange={() => setSpecies(value)}
                      className="sr-only"
                    />
                    <span aria-hidden className="text-2xl">{value === "Cat" ? "🐈" : "🐕"}</span>
                    {value === "Cat" ? "Kedi" : "Köpek"}
                  </label>
                ))}
              </div>
            </fieldset>

            <Field label="Açıklama" htmlFor="description" hint="Renk, tasma, ayırt edici işaretler, huyu…" error={fieldErrors.description}>
              <TextArea id="description" rows={4} maxLength={1000} value={description} onChange={(e) => setDescription(e.target.value)} />
            </Field>
          </FormSection>

          <FormSection step={2} title="Nerede ve ne zaman?" description="Tam nokta yalnız size görünür; ilanda yaklaşık bölge gösterilir.">
            <div className="grid gap-5 sm:grid-cols-2">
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
                hint="Herkese açık görünür. Örn. Kadıköy, Moda. Ev adresi yazmayın."
                error={fieldErrors.areaname}
              >
                <TextInput id="areaName" required maxLength={120} value={areaName} onChange={(e) => setAreaName(e.target.value)} />
              </Field>
            </div>

            <LocationPicker
              id="location"
              label="Son görüldüğü yer"
              help="Haritaya dokunarak yaklaşık konumu seçin."
              value={location}
              onChange={setLocation}
              error={fieldErrors.location ?? fieldErrors.latitude ?? fieldErrors.longitude}
            />
          </FormSection>

          <FormSection step={3} title="Fotoğraf" description="Net, yakından çekilmiş bir fotoğraf tanınmayı çok kolaylaştırır.">
            <PhotoInput id="photo" label="İlan fotoğrafı (isteğe bağlı)" file={photo} onChange={setPhoto} serverError={fieldErrors.photo} />
          </FormSection>

          <FormSection step={4} title="İletişim ve görünürlük" description="Tümü isteğe bağlı; sonradan değiştirebilirsiniz.">
            <ContactFields idPrefix="contact" value={contact} onChange={setContact} errors={fieldErrors} />

            <label htmlFor="listedPublicly" className="flex cursor-pointer items-start gap-3 rounded-2xl bg-stone-50 p-4 text-sm text-stone-800 ring-1 ring-stone-200">
              <input id="listedPublicly" type="checkbox" checked={listedPublicly}
                onChange={(e) => setListedPublicly(e.target.checked)} className="mt-0.5 size-5 shrink-0 accent-amber-700" />
              <span>
                <strong>Kayıp ilanları listesinde göster.</strong> İşareti kaldırırsanız ilan listede ve semt aramasında
                görünmez; yalnız bağlantıyı paylaştığınız kişiler ve yakında bir hayvan gördüğünü bildirenler bulabilir.
              </span>
            </label>
          </FormSection>

          <Button type="submit" size="lg" busy={busy} className="w-full sm:w-auto sm:self-end">
            {busy ? "Kaydediliyor…" : "İlanı yayınla"}
          </Button>
        </form>
      </Card>
    </div>
  );
}
