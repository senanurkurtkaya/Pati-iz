"use client";

import { Field, TextInput } from "@/components/ui";

export interface ContactValue {
  phone: string;
  email: string;
  consent: boolean;
}

export const emptyContact: ContactValue = { phone: "", email: "", consent: false };

/** API'nin domain hata kodunu (ör. case.contactPhone) form alanına eşler. */
export function contactFieldError(code: string | undefined, message: string): Record<string, string> {
  switch (code) {
    case "case.contactPhone": return { contactphone: message };
    case "case.contactEmail": return { contactemail: message };
    case "case.contactConsent": return { contactconsent: message };
    default: return {};
  }
}

/**
 * İlan sahibinin herkese açık iletişim bilgisi (isteğe bağlı). Bilgi yazılırsa KVKK kapsamında açık rıza
 * kutusu zorunludur; rıza metni neyin, kime, ne kadar süreyle gösterileceğini söyler.
 */
export function ContactFields({
  idPrefix,
  value,
  onChange,
  errors,
}: {
  idPrefix: string;
  value: ContactValue;
  onChange: (value: ContactValue) => void;
  errors: Record<string, string>;
}) {
  const hasAny = value.phone.trim() !== "" || value.email.trim() !== "";
  const consentId = `${idPrefix}-consent`;
  return (
    <fieldset className="flex flex-col gap-3 rounded-xl border border-stone-300 p-4">
      <legend className="px-1 text-sm font-semibold text-stone-900">Bulan kişi size nasıl ulaşsın? (isteğe bağlı)</legend>
      <p className="text-xs text-stone-600">
        Yazarsanız ilan sayfasında &quot;İletişim bilgisini göster&quot; düğmesiyle görünür. Boş bırakırsanız size
        yalnız sitedeki ihbar formu ve e-posta bildirimleriyle ulaşılır.
      </p>
      <Field label="Telefon" htmlFor={`${idPrefix}-phone`} hint="Örn. 0532 123 45 67" error={errors.contactphone}>
        <TextInput id={`${idPrefix}-phone`} type="tel" inputMode="tel" autoComplete="tel" maxLength={32}
          value={value.phone} aria-invalid={errors.contactphone ? true : undefined}
          aria-describedby={errors.contactphone ? `${idPrefix}-phone-error` : undefined}
          onChange={(e) => onChange({ ...value, phone: e.target.value })} />
      </Field>
      <Field label="E-posta" htmlFor={`${idPrefix}-email`} error={errors.contactemail}>
        <TextInput id={`${idPrefix}-email`} type="email" autoComplete="email" maxLength={254}
          value={value.email} aria-invalid={errors.contactemail ? true : undefined}
          aria-describedby={errors.contactemail ? `${idPrefix}-email-error` : undefined}
          onChange={(e) => onChange({ ...value, email: e.target.value })} />
      </Field>
      <div className="flex flex-col gap-1">
        <label htmlFor={consentId} className="flex cursor-pointer items-start gap-3 text-sm text-stone-800">
          <input id={consentId} type="checkbox" checked={value.consent} disabled={!hasAny && !value.consent}
            aria-invalid={errors.contactconsent ? true : undefined}
            aria-describedby={errors.contactconsent ? `${consentId}-error` : undefined}
            onChange={(e) => onChange({ ...value, consent: e.target.checked })}
            className="mt-0.5 size-5 shrink-0 accent-amber-700" />
          <span>
            Yazdığım telefon ve/veya e-posta adresinin, kayıp hayvanımı bulan kişilerin bana ulaşabilmesi için ilan
            sayfasında herkese gösterilmesine <strong>açık rıza veriyorum</strong>. Bilgi, ilan kapandıktan en geç
            30 gün sonra silinir; rızamı istediğim zaman bilgiyi silerek geri alabilirim.{" "}
            <a href="/aydinlatma" target="_blank" className="font-medium text-amber-800 underline">Aydınlatma Metni</a>
          </span>
        </label>
        {errors.contactconsent && (
          <p id={`${consentId}-error`} className="text-xs font-medium text-red-700">{errors.contactconsent}</p>
        )}
      </div>
    </fieldset>
  );
}
