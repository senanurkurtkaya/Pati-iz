import type { CaseStatus, SightingStatus, Species } from "./types";

export const speciesLabel: Record<Species, string> = { Cat: "Kedi", Dog: "Köpek" };

export const caseStatusLabel: Record<CaseStatus, string> = {
  Open: "Aranıyor",
  Found: "Bulundu",
  Closed: "Kapatıldı",
  Archived: "Arşivde",
  Removed: "Kaldırıldı",
};

/** "1.234" biçiminde (tr-TR binlik ayırıcı). */
export function formatCount(value: number): string {
  return new Intl.NumberFormat("tr-TR").format(value);
}

/** Yalnız tarih (yerel). */
export function formatLocalDate(isoUtc: string): string {
  return new Intl.DateTimeFormat("tr-TR", { dateStyle: "long" }).format(new Date(isoUtc));
}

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

/** UTC ISO zamanı → <input type="datetime-local"> değeri (tarayıcının yerel saati). */
export function utcIsoToLocalInput(isoUtc: string): string {
  const d = new Date(isoUtc);
  d.setSeconds(0, 0);
  const offset = d.getTimezoneOffset() * 60_000;
  return new Date(d.getTime() - offset).toISOString().slice(0, 16);
}

const relative = new Intl.RelativeTimeFormat("tr-TR", { numeric: "auto" });

/** "3 gün önce", "dün", "2 saat önce" (yalnız istemcide çağrılmalı; sunucu saatine bağlı kalmasın). */
export function formatRelative(isoUtc: string, now: number = Date.now()): string {
  const seconds = Math.round((new Date(isoUtc).getTime() - now) / 1000);
  const abs = Math.abs(seconds);
  if (abs < 60) return "az önce";
  if (abs < 3600) return relative.format(Math.round(seconds / 60), "minute");
  if (abs < 86_400) return relative.format(Math.round(seconds / 3600), "hour");
  if (abs < 30 * 86_400) return relative.format(Math.round(seconds / 86_400), "day");
  if (abs < 365 * 86_400) return relative.format(Math.round(seconds / (30 * 86_400)), "month");
  return relative.format(Math.round(seconds / (365 * 86_400)), "year");
}
