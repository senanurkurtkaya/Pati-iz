import type { CaseStatus, SightingStatus, Species } from "./types";

export const speciesLabel: Record<Species, string> = { Cat: "Kedi", Dog: "Köpek" };

export const caseStatusLabel: Record<CaseStatus, string> = {
  Open: "Aranıyor",
  Found: "Bulundu",
  Closed: "Kapatıldı",
};

export const sightingStatusLabel: Record<SightingStatus, string> = {
  Pending: "İncelenmedi",
  Relevant: "İlgili",
  Dismissed: "İlgisiz",
};

/** UTC ISO zamanı tarayıcının yerel saat diliminde gösterir. */
export function formatLocalDateTime(isoUtc: string): string {
  return new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium", timeStyle: "short" }).format(new Date(isoUtc));
}

/** <input type="datetime-local"> değeri (yerel saat) → UTC ISO 8601. */
export function localInputToUtcIso(value: string): string {
  return new Date(value).toISOString();
}

/** Şimdiki yerel zaman, datetime-local girdisi biçiminde (dakika hassasiyeti). */
export function nowAsLocalInput(): string {
  const d = new Date();
  d.setSeconds(0, 0);
  const offset = d.getTimezoneOffset() * 60_000;
  return new Date(d.getTime() - offset).toISOString().slice(0, 16);
}

export function formatCoordinate(value: number): string {
  return value.toFixed(5);
}
