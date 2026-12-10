// API sözleşmeleri (backend: PatiIz.Api.Contracts). Frontend backend koduna referans vermez.

export type Species = "Cat" | "Dog";
/** Archived: uzun süre onaylanmadı (sahip yeniden açabilir). Removed: moderatör kaldırdı. */
export type CaseStatus = "Open" | "Found" | "Closed" | "Archived" | "Removed";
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
  /** Yeni ihbarlar için e-posta bildirimi açık mı? */
  notifyOnNewSightings: boolean;
  /** İyimser eşzamanlılık sürümü: düzenleme isteğinde geri gönderilir. */
  version: number;
  /** Herkese açık "Kayıp ilanları" listesinde görünüyor mu? */
  listedPublicly: boolean;
  /** Bulan kişinin görebileceği iletişim bilgisi (açık rızayla). */
  contactPhone: string | null;
  contactEmail: string | null;
  viewCount: number;
  /** Açık ilan bu tarihte arşive alınır ("Hâlâ arıyorum" ile ertelenir). */
  archiveDueAtUtc: string | null;
  /** Moderatör kaldırdıysa gerekçesi. */
  removalReason: string | null;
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
  viewCount: number;
  /** Sahip iletişim bilgisi paylaştı mı? Bilginin kendisi ayrı uçtan, "Göster" ile alınır. */
  hasContact: boolean;
}

export interface PublicContact {
  phone: string | null;
  email: string | null;
}

export type ReportReason = "Fake" | "Inappropriate" | "AlreadyFound" | "Duplicate" | "Other";

export interface Sighting {
  id: string;
  seenAtUtc: string;
  /** Saklama süresi (vaka kapandıktan 90 gün) dolunca null. */
  location: GeoPoint | null;
  note: string | null;
  status: SightingStatus;
  createdAtUtc: string;
  photoUrl: string | null;
  /** İhbarcının rızayla verdiği telefon/e-posta; yalnız sahibe döner, 30 gün sonra silinir. */
  reporterContact: string | null;
  locationErasedAtUtc: string | null;
}

export interface ProblemDetails {
  status?: number;
  title?: string;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
}

export interface LogoutResponse {
  /** Keycloak oturumunu kapatma adresi (id_token_hint ile); dönüş ana sayfaya. */
  logoutUrl: string;
}

/** "Bir hayvan gördüm" araması: yakındaki açık ilanlar. Mesafe 0,5 km'ye yuvarlanmıştır. */
export interface CandidateCase {
  publicId: string;
  petName: string;
  species: Species;
  areaName: string;
  lastSeenAtUtc: string;
  photoUrl: string | null;
  approximateDistanceKm: number;
  hoursApart: number;
  score: number;
}

/** Herkese açık ilan kartı: konum yok, yalnızca semt/mahalle adı. */
export interface PublicCaseCard {
  publicId: string;
  petName: string;
  species: Species;
  areaName: string;
  lastSeenAtUtc: string;
  createdAtUtc: string;
  photoUrl: string | null;
  viewCount: number;
}

export interface PublicCaseList {
  items: PublicCaseCard[];
  /** Sonraki sayfa için `cursor`; son sayfada null. */
  nextCursor: string | null;
}
