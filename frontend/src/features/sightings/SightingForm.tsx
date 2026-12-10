"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { LocationPicker } from "@/components/map/LocationPicker";
import { PhotoInput } from "@/components/PhotoInput";
import { Alert, Button, Field, TextArea, TextInput, focusFirstInvalid } from "@/components/ui";
import { ApiError, postForm } from "@/lib/api";
import { localInputToUtcIso, nowAsLocalInput } from "@/lib/format";
import type { GeoPoint } from "@/lib/types";

/**
 * Hesap gerektirmeyen ihbar formu. Vaka kapalıysa sayfa formu göstermez; bu yalnız arayüz
 * kolaylığıdır, API kapalı vakaya gelen ihbarı 409 ile reddeder.
 */
export function SightingForm({
  publicId,
  petName,
  initialCenter,
}: {
  publicId: string;
  petName: string;
  initialCenter: GeoPoint;
}) {
  const [seenAt, setSeenAt] = useState(nowAsLocalInput);
  const [location, setLocation] = useState<GeoPoint | null>(null);
  const [note, setNote] = useState("");
  const [photo, setPhoto] = useState<File | null>(null);
  const [contact, setContact] = useState("");
  const [contactConsent, setContactConsent] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [state, setState] = useState<"form" | "sent" | "closed">("form");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setFieldErrors({});
    if (!location) {
      setFieldErrors({ location: "Haritaya dokunarak gördüğünüz yeri seçin." });
      setError("Lütfen işaretli alanları düzeltin.");
      focusFirstInvalid(event.currentTarget as HTMLFormElement);
      return;
    }
    if (contact.trim() && !contactConsent) {
      setFieldErrors({ contactconsent: "İletişim bilginizin ilan sahibiyle paylaşılmasına onay verin ya da alanı boş bırakın." });
      setError("Lütfen işaretli alanları düzeltin.");
      focusFirstInvalid(event.currentTarget as HTMLFormElement);
      return;
    }

    const form = new FormData();
    form.set("seenAt", localInputToUtcIso(seenAt));
    form.set("latitude", String(location.latitude));
    form.set("longitude", String(location.longitude));
    if (note.trim()) form.set("note", note);
    if (photo) form.set("photo", photo);
    if (contact.trim()) {
      form.set("contact", contact.trim());
      form.set("contactConsent", String(contactConsent));
    }

    setBusy(true);
    try {
      await postForm(`/api/public/cases/${publicId}/sightings`, form);
      setState("sent");
    } catch (e) {
      if (e instanceof ApiError) {
        if (e.code === "case_not_open") {
          setState("closed");
          return;
        }
        const errors = e.fieldErrors;
        if (e.code === "sighting.contactConsent") errors.contactconsent = e.message;
        if (e.code === "sighting.contact") errors.contact = e.message;
        if (e.code === "invalid_image" || e.status === 413) errors.photo = e.message;
        setFieldErrors(errors);
        setError(e.message);
      } else {
        setError("Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.");
      }
    } finally {
      setBusy(false);
    }
  }

  if (state === "sent") {
    return (
      <Alert tone="success">
        <p className="font-semibold">Teşekkürler! İhbarınız {petName} için ilan sahibine iletildi.</p>
        <p className="mt-1">Başka bir yerde görürseniz sayfayı yenileyip yeni ihbar bırakabilirsiniz.</p>
      </Alert>
    );
  }
  if (state === "closed") {
    return <Alert tone="info">Bu ilan az önce kapatıldı; yeni ihbar alınmıyor.</Alert>;
  }

  return (
    <form onSubmit={onSubmit} className="flex flex-col gap-5" noValidate>
      <p className="text-sm text-stone-600">
        Hesap açmanız gerekmez; iletişim bilgisi isteğe bağlıdır. Konumunuz yalnızca ilan sahibine gösterilir.
      </p>
      {error && <Alert>{error}</Alert>}

      <Field label="Ne zaman gördünüz?" htmlFor="seenAt" error={fieldErrors.seenat}>
        <TextInput
          id="seenAt"
          type="datetime-local"
          required
          max={nowAsLocalInput()}
          value={seenAt}
          onChange={(e) => setSeenAt(e.target.value)}
        />
      </Field>

      <LocationPicker
        id="location"
        label="Nerede gördünüz?"
        help="Haritaya dokunarak gördüğünüz yeri seçin ya da bulunduğunuz konumu kullanın."
        value={location}
        onChange={setLocation}
        initialCenter={initialCenter}
        error={fieldErrors.location ?? fieldErrors.latitude ?? fieldErrors.longitude}
      />

      <Field label="Açıklama (isteğe bağlı)" htmlFor="note" hint="Ne yapıyordu, hangi yöne gitti?" error={fieldErrors.note}>
        <TextArea id="note" maxLength={1000} value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>

      <PhotoInput id="photo" label="Fotoğraf (isteğe bağlı)" file={photo} onChange={setPhoto} serverError={fieldErrors.photo} />

      <fieldset className="flex flex-col gap-3 rounded-xl border border-stone-200 p-3">
        <legend className="px-1 text-sm font-medium text-stone-800">Size ulaşılsın mı? (isteğe bağlı)</legend>
        <Field
          label="Telefon veya e-posta"
          htmlFor="contact"
          hint="Yalnız ilan sahibi görür; herkese açık sayfada hiç gösterilmez. İlan kapandıktan 30 gün sonra silinir."
          error={fieldErrors.contact}
        >
          <TextInput
            id="contact"
            autoComplete="tel"
            inputMode="text"
            maxLength={120}
            value={contact}
            onChange={(e) => {
              setContact(e.target.value);
              if (!e.target.value.trim()) setContactConsent(false);
            }}
          />
        </Field>
        {contact.trim() && (
          <div>
            <label className="flex items-start gap-2 text-sm text-stone-800">
              <input
                type="checkbox"
                className="mt-1 accent-amber-700"
                checked={contactConsent}
                aria-invalid={Boolean(fieldErrors.contactconsent)}
                onChange={(e) => setContactConsent(e.target.checked)}
              />
              <span>
                İletişim bilgimin yalnız bu ilanın sahibiyle, bana ulaşabilmesi için paylaşılmasına açık rıza veriyorum.{" "}
                <Link href="/aydinlatma" target="_blank" className="font-semibold text-amber-700 underline">
                  Aydınlatma Metni
                </Link>
              </span>
            </label>
            {fieldErrors.contactconsent && (
              <p className="mt-1 text-xs font-medium text-red-700">{fieldErrors.contactconsent}</p>
            )}
          </div>
        )}
      </fieldset>

      <Button type="submit" busy={busy}>
        {busy ? "Gönderiliyor…" : "İhbarı gönder"}
      </Button>
    </form>
  );
}
