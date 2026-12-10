"use client";

import type { ProblemDetails } from "./types";

/** API'nin ProblemDetails yanıtından üretilen hata. */
export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly problem: ProblemDetails,
  ) {
    super(problem.detail ?? problem.title ?? "Beklenmeyen bir hata oluştu.");
  }

  get code(): string | undefined {
    return this.problem.code;
  }

  /** Alan bazlı doğrulama hataları (ValidationProblemDetails), anahtarlar küçük harfe çevrilir. */
  get fieldErrors(): Record<string, string> {
    const result: Record<string, string> = {};
    for (const [key, messages] of Object.entries(this.problem.errors ?? {})) {
      if (messages.length > 0) result[key.toLowerCase()] = messages[0];
    }
    return result;
  }
}

let csrfToken: string | null = null;

async function fetchCsrfToken(): Promise<string> {
  const res = await fetch("/api/auth/csrf", { credentials: "same-origin", cache: "no-store" });
  if (!res.ok) throw await toApiError(res);
  const body = (await res.json()) as { token: string };
  csrfToken = body.token;
  return body.token;
}

/** Giriş/çıkıştan sonra çağrılmalı: antiforgery token'ı kimliğe bağlıdır. */
export function resetCsrfToken(): void {
  csrfToken = null;
}

async function toApiError(res: Response): Promise<ApiError> {
  let problem: ProblemDetails = { status: res.status };
  try {
    const type = res.headers.get("content-type") ?? "";
    if (type.includes("json")) problem = { status: res.status, ...(await res.json()) };
  } catch {
    // gövde okunamadı; durum koduna göre mesaj üretilecek
  }
  if (!problem.detail && !problem.title) problem.detail = defaultMessage(res.status);
  if (problem.status === 401 && !problem.detail) problem.detail = defaultMessage(401);
  return new ApiError(res.status, problem);
}

function defaultMessage(status: number): string {
  switch (status) {
    case 401:
      return "Bu işlem için giriş yapmanız gerekiyor.";
    case 403:
      return "Bu işlem için yetkiniz yok.";
    case 404:
      return "Kayıt bulunamadı.";
    case 413:
      return "Gönderilen dosya çok büyük.";
    case 429:
      return "Çok fazla istek gönderildi. Lütfen biraz sonra tekrar deneyin.";
    case 502:
    case 503:
      return "Servis geçici olarak kullanılamıyor. Lütfen biraz sonra tekrar deneyin.";
    default:
      return "Beklenmeyen bir hata oluştu.";
  }
}

const UNSAFE = new Set(["POST", "PUT", "PATCH", "DELETE"]);

/**
 * Aynı-origin /api çağrısı. Yazma isteklerine X-XSRF-TOKEN ekler; token süresi dolmuşsa
 * (csrf_failed) bir kez yenileyip tekrar dener.
 */
export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const method = (init.method ?? "GET").toUpperCase();

  const send = async (token: string | null) => {
    const headers = new Headers(init.headers);
    headers.set("accept", "application/json");
    if (token) headers.set("x-xsrf-token", token);
    return fetch(path, { ...init, method, headers, credentials: "same-origin", cache: "no-store" });
  };

  let token = UNSAFE.has(method) ? (csrfToken ?? (await fetchCsrfToken())) : null;
  let res = await send(token);

  if (res.status === 400 && token) {
    const error = await toApiError(res.clone());
    if (error.code === "csrf_failed") {
      token = await fetchCsrfToken();
      res = await send(token);
    }
  }

  if (!res.ok) throw await toApiError(res);
  // 202/204 ve gövdesiz yanıtlar: okunacak JSON yok.
  if (res.status === 204 || !(res.headers.get("content-type") ?? "").includes("json")) return undefined as T;
  return (await res.json()) as T;
}

export function postJson<T>(path: string, body: unknown, method = "POST"): Promise<T> {
  return apiFetch<T>(path, {
    method,
    headers: { "content-type": "application/json" },
    body: JSON.stringify(body),
  });
}

export function postForm<T>(path: string, form: FormData): Promise<T> {
  return apiFetch<T>(path, { method: "POST", body: form });
}

export function putForm<T>(path: string, form: FormData): Promise<T> {
  return apiFetch<T>(path, { method: "PUT", body: form });
}
