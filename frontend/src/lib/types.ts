// API sözleşmeleri (backend: PatiIz.Api.Contracts). Frontend backend koduna referans vermez.

export type Species = "Cat" | "Dog";
export type CaseStatus = "Open" | "Found" | "Closed";
export type SightingStatus = "Pending" | "Relevant" | "Dismissed";

export interface GeoPoint {
  latitude: number;
  longitude: number;
}

export interface CurrentUser {
  id: string;
  email: string;
}

export interface OwnerCase {
  id: string;
  publicId: string;
  petName: string;
  species: Species;
  description: string | null;
  lastSeenAtUtc: string;
  lastSeenLocation: GeoPoint;
  areaName: string;
  status: CaseStatus;
  createdAtUtc: string;
  closedAtUtc: string | null;
  photoUrl: string | null;
  sightingCount: number;
  pendingSightingCount: number;
}

export interface PublicCase {
  publicId: string;
  petName: string;
  species: Species;
  description: string | null;
  lastSeenAtUtc: string;
  areaName: string;
  approximateLocation: GeoPoint;
  approximateRadiusMeters: number;
  status: CaseStatus;
  closedAtUtc: string | null;
  acceptsSightings: boolean;
  photoUrl: string | null;
}

export interface Sighting {
  id: string;
  seenAtUtc: string;
  location: GeoPoint;
  note: string | null;
  status: SightingStatus;
  createdAtUtc: string;
  photoUrl: string | null;
}

export interface ProblemDetails {
  status?: number;
  title?: string;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
}
