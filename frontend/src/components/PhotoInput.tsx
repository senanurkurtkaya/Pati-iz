"use client";

import { useEffect, useMemo, useState } from "react";
import { ACCEPTED_PHOTO_TYPES, validatePhoto } from "@/lib/photo";
import { Field } from "./ui";

/** Fotoğraf seçimi + önizleme + istemci ön kontrolü (tür ve 5 MB). */
export function PhotoInput({
  id,
  label,
  hint,
  file,
  onChange,
  serverError,
}: {
  id: string;
  label: string;
  hint?: string;
  file: File | null;
  onChange: (file: File | null) => void;
  serverError?: string;
}) {
  const [error, setError] = useState<string | null>(null);
  const preview = useMemo(() => (file ? URL.createObjectURL(file) : null), [file]);

  useEffect(() => {
    if (!preview) return;
    return () => URL.revokeObjectURL(preview);
  }, [preview]);

  return (
    <Field label={label} htmlFor={id} hint={hint ?? "JPEG, PNG veya WebP · en fazla 5 MB"} error={error ?? serverError}>
      <input
        id={id}
        type="file"
        accept={ACCEPTED_PHOTO_TYPES.join(",")}
        aria-invalid={Boolean(error ?? serverError)}
        className="block w-full text-sm text-stone-700 file:mr-3 file:rounded-lg file:border-0 file:bg-amber-100 file:px-3 file:py-2 file:font-semibold file:text-amber-900 hover:file:bg-amber-200"
        onChange={(event) => {
          const selected = event.target.files?.[0] ?? null;
          const problem = selected ? validatePhoto(selected) : null;
          setError(problem);
          if (problem) {
            event.target.value = "";
            onChange(null);
            return;
          }
          onChange(selected);
        }}
      />
      {file && preview && (
        // eslint-disable-next-line @next/next/no-img-element -- yerel blob önizlemesi
        <img src={preview} alt="Seçilen fotoğrafın önizlemesi" className="mt-2 max-h-48 w-auto rounded-xl object-cover" />
      )}
    </Field>
  );
}
