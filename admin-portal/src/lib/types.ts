// Moderasyon API sözleşmeleri (backend: PatiIz.Api.Contracts.AdminContracts, Application.Moderation).

export type Species = "Cat" | "Dog";
export type CaseStatus = "Open" | "Found" | "Closed" | "Archived" | "Removed";
export type ReportReason = "Fake" | "Inappropriate" | "AlreadyFound" | "Duplicate" | "Other";
export type ReportResolution = "Dismissed" | "CaseRemoved";

export interface CurrentUser { id: string; email: string }

export interface Dashboard {
  openCases: number;
  archivedCases: number;
  removedCases: number;
  pendingReports: number;
  totalViews: number;
  casesLast7Days: number;
  sightingsLast7Days: number;
}

export interface ReportItem {
  id: string;
  reason: ReportReason;
  note: string | null;
  createdAtUtc: string;
  resolvedAtUtc: string | null;
  resolution: ReportResolution | null;
  caseId: string;
  casePublicId: string;
  petName: string;
  caseStatus: CaseStatus;
}

export interface CaseRow {
  id: string;
  publicId: string;
  petName: string;
  species: Species;
  areaName: string;
  status: CaseStatus;
  createdAtUtc: string;
  activeSinceUtc: string;
  listedPublicly: boolean;
  views: number;
  sightings: number;
  pendingReports: number;
  photoUrl: string | null;
}

export interface CasePage { items: CaseRow[]; total: number; page: number; pageSize: number }

export interface CaseDetail {
  summary: CaseRow;
  description: string | null;
  lastSeenAtUtc: string;
  closedAtUtc: string | null;
  removalReason: string | null;
  contactPhone: string | null;
  contactEmail: string | null;
  reports: ReportItem[];
}

export interface ProblemDetails { status?: number; title?: string; detail?: string; code?: string; errors?: Record<string, string[]> }

export const speciesLabel: Record<Species, string> = { Cat: "Kedi", Dog: "Köpek" };

export const statusLabel: Record<CaseStatus, string> = {
  Open: "Yayında",
  Found: "Bulundu",
  Closed: "Kapatıldı",
  Archived: "Arşivde",
  Removed: "Kaldırıldı",
};

export const reasonLabel: Record<ReportReason, string> = {
  Fake: "Sahte / dolandırıcılık",
  Inappropriate: "Uygunsuz içerik",
  AlreadyFound: "Bulunmuş ama açık",
  Duplicate: "Mükerrer ilan",
  Other: "Diğer",
};

export function formatDateTime(isoUtc: string): string {
  return new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium", timeStyle: "short" }).format(new Date(isoUtc));
}

export function formatCount(value: number): string {
  return new Intl.NumberFormat("tr-TR").format(value);
}
