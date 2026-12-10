"use client";

import { useState, type FormEvent } from "react";
import { LocationPicker } from "@/components/map/LocationPicker";
import { PhotoInput } from "@/components/PhotoInput";
import { Alert, Button, Field, TextArea, TextInput } from "@/components/ui";
import { ApiError, postJson, putForm } from "@/lib/api";
import { localInputToUtcIso, nowAsLocalInput, utcIsoToLocalInput } from "@/lib/format";
import type { GeoPoint, OwnerCase } from "@/lib/types";

/**
 * Açık vakanın metin/konum düzenlemesi ve fotoğraf değişimi. Düzenleme, görülen `version` ile gönderilir;
 * başka bir sekmede/cihazda değişmişse API 409 döner ve en güncel hâl yüklenir.
 */
export function CaseEditPanel({
  item,
  onSaved,
  onConflict,
  onClose,
}: {
  item: OwnerCase;
  onSaved: (updated: OwnerCase) => void;
  onConflict: () => Promise<void>;
  onClose: () => void;
}) {
  const [petName, setPetName] = useState(item.petName);
  const [description, setDescription] = useState(item.description ?? "");
  const [lastSeenAt, setLastSeenAt] = useState(() => utcIsoToLocalInput(item.lastSeenAtUtc));
  const [areaName, setAreaName] = useState(item.areaName);
  const [location, setLocation] = useState<GeoPoint | null>(item.lastSeenLocation);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  const [photo, setPhoto] = useState<File | null>(null);
  const [photoBusy, setPhotoBusy] = useState(false);
  const [photoError, setPhotoError] = useState<string | undefined>();
  const [photoKey, setPhotoKey] = useState(0);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setFieldErrors({});
    if (!location) {
      setFieldErrors({ location: "Haritadan konum seçin." });
      return;
    }
    setBusy(true);
    try {
      const updated = await postJson<OwnerCase>(
        `/api/cases/${item.id}`,
        {
          petName,
          description: description.trim() || null,
          lastSeenAt: localInputToUtcIso(lastSeenAt),
          latitude: location.latitude,
          longitude: location.longitude,
          areaName,
          version: item.version,
        },
        "PATCH",
      );
      onSaved(updated);
      onClose();
    } catch (e) {
      if (e instanceof ApiError) {
        if (e.code === "concurrency_conflict") {
          await onConflict();
          setError("İlan siz düzenlerken başka bir yerden değiştirildi. En güncel hâli yüklendi; değişikliklerinizi tekrar uygulayın.");
        } else {
          setFieldErrors(e.fieldErrors);
          setError(e.message);
        }
      } else {
        setError("Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.");
      }
    } finally {
      setBusy(false);
    }
  }

  async function onReplacePhoto() {
    if (!photo) return;
    setPhotoBusy(true);
    setPhotoError(undefined);
    try {
      const form = new FormData();
      form.set("photo", photo);
      onSaved(await putForm<OwnerCase>(`/api/cases/${item.id}/photo`, form));
      setPhoto(null);
      setPhotoKey((k) => k + 1);
    } catch (e) {
      setPhotoError(e instanceof ApiError ? e.message : "Fotoğraf yüklenemedi.");
    } finally {
      setPhotoBusy(false);
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <form onSubmit={onSubmit} className="flex flex-col gap-5" noValidate>
        {error && <Alert>{error}</Alert>}
        <Field label="Hayvanın adı" htmlFor="edit-petName" error={fieldErrors.petname}>
          <TextInput id="edit-petName" required maxLength={60} value={petName} onChange={(e) => setPetName(e.target.value)} />
        </Field>
        <Field label="Açıklama" htmlFor="edit-description" error={fieldErrors.description}>
          <TextArea id="edit-description" maxLength={1000} value={description} onChange={(e) => setDescription(e.target.value)} />
        </Field>
        <Field label="Son görülme zamanı" htmlFor="edit-lastSeenAt" error={fieldErrors.lastseenat}>
          <TextInput
            id="edit-lastSeenAt"
            type="datetime-local"
            required
            max={nowAsLocalInput()}
            value={lastSeenAt}
            onChange={(e) => setLastSeenAt(e.target.value)}
          />
        </Field>
        <Field label="Semt / mahalle" htmlFor="edit-areaName" hint="Herkese açık sayfada görünür." error={fieldErrors.areaname}>
          <TextInput id="edit-areaName" required maxLength={120} value={areaName} onChange={(e) => setAreaName(e.target.value)} />
        </Field>
        <LocationPicker
          id="edit-location"
          label="Son görüldüğü yer"
          help="Konumu değiştirmek için haritaya dokunun."
          value={location}
          onChange={setLocation}
          initialCenter={item.lastSeenLocation}
          error={fieldErrors.location ?? fieldErrors.latitude ?? fieldErrors.longitude}
        />
        <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
          <Button type="submit" busy={busy}>Kaydet</Button>
          <Button type="button" variant="secondary" onClick={onClose} disabled={busy}>Vazgeç</Button>
        </div>
      </form>

      <div className="flex flex-col gap-3 border-t border-stone-200 pt-4">
        <PhotoInput
          key={photoKey}
          id="edit-photo"
          label={item.photoUrl ? "Fotoğrafı değiştir" : "Fotoğraf ekle"}
          file={photo}
          onChange={setPhoto}
          serverError={photoError}
        />
        <Button type="button" variant="secondary" onClick={onReplacePhoto} busy={photoBusy} disabled={!photo}>
          Fotoğrafı yükle
        </Button>
      </div>
    </div>
  );
}
