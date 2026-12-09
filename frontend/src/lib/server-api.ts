import "server-only";
import { cache } from "react";
import type { PublicCase } from "./types";

function apiBaseUrl(): string {
  return process.env.API_INTERNAL_URL ?? "http://localhost:5080";
}

/**
 * Herkese açık vakayı sunucu tarafında (servis adıyla) okur. Aynı istekte metadata ve sayfa
 * için tek çağrı yapılır. Bulunamazsa null; diğer hatalar sayfanın hata sınırına düşer.
 */
export const getPublicCase = cache(async (publicId: string): Promise<PublicCase | null> => {
  const res = await fetch(`${apiBaseUrl()}/api/public/cases/${encodeURIComponent(publicId)}`, {
    cache: "no-store",
    headers: { accept: "application/json" },
  });
  if (res.status === 404) return null;
  if (!res.ok) throw new Error(`Public case request failed with ${res.status}`);
  return (await res.json()) as PublicCase;
});
