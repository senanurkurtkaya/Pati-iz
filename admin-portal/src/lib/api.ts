"use client";

import type { ProblemDetails } from "./types";

export class ApiError extends Error {
  constructor(public readonly status: number, public readonly problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? defaultMessage(status));
  }

  get code(): string | undefined {
    return this.problem.code;
  }

  get fieldErrors(): Record<string, string> {
    const result: Record<string, string> = {};
    for (const [key, messages] of Object.entries(this.problem.errors ?? {})) {
      if (messages.length > 0) result[key.toLowerCase()] = messages[0];
    }
    return result;
  }
}

function defaultMessage(status: number): string {
  switch (status) {
    case 401: return "Oturumunuz kapandı. Yeniden giriş yapın.";
    case 403: return "Bu işlem için yetkiniz yok.";
    case 404: return "Kayıt bulunamadı.";
    case 409: return "Kayıt başka bir işlemle değişti. Sayfayı yenileyin.";
    default: return "Beklenmeyen bir hata oluştu.";
  }
}

async function toApiError(res: Response): Promise<ApiError> {
  let problem: ProblemDetails = { status: res.status };
  try {
    if ((res.headers.get("content-type") ?? "").includes("json")) problem = { status: res.status, ...(await res.json()) };
  } catch {
    // gövde okunamadı
  }
  return new ApiError(res.status, problem);
}

let csrfToken: string | null = null;

/** Token moderatör kimliğine bağlıdır; yalnız oturum açıkken alınabilir. */
async function fetchCsrfToken(): Promise<string> {
  const res = await fetch("/api/admin/auth/csrf", { credentials: "same-origin", cache: "no-store" });
  if (!res.ok) throw await toApiError(res);
  csrfToken = ((await res.json()) as { token: string }).token;
  return csrfToken;
}

const UNSAFE = new Set(["POST", "PUT", "PATCH", "DELETE"]);

export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const method = (init.method ?? "GET").toUpperCase();
  const send = (token: string | null) => {
    const headers = new Headers(init.headers);
    headers.set("accept", "application/json");
    if (token) headers.set("x-xsrf-token", token);
    return fetch(path, { ...init, method, headers, credentials: "same-origin", cache: "no-store" });
  };

  let token = UNSAFE.has(method) ? (csrfToken ?? (await fetchCsrfToken())) : null;
  let res = await send(token);
  if (res.status === 400 && token && (await toApiError(res.clone())).code === "csrf_failed") {
    token = await fetchCsrfToken();
    res = await send(token);
  }
  if (!res.ok) throw await toApiError(res);
  if (res.status === 204 || !(res.headers.get("content-type") ?? "").includes("json")) return undefined as T;
  return (await res.json()) as T;
}

export function postJson<T>(path: string, body?: unknown): Promise<T> {
  return apiFetch<T>(path, {
    method: "POST",
    headers: body === undefined ? undefined : { "content-type": "application/json" },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
}
