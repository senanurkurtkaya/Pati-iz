import type { NextRequest } from "next/server";

/**
 * Yönetim portalının API proxy'si. Yalnız /api/admin/* iletilir: portal, kullanıcı uçlarına (/api/cases,
 * /api/auth …) erişemez. Hedef API_INTERNAL_URL (Docker'da http://api:8080), çalışma anında okunur.
 * Çerezler (patiiz.admin + antiforgery) ve X-XSRF-TOKEN başlığı olduğu gibi taşınır.
 */

const FORWARDED_REQUEST_HEADERS = ["accept", "accept-language", "content-type", "content-length", "cookie", "x-xsrf-token", "user-agent"];

const DROPPED_RESPONSE_HEADERS = new Set([
  "connection", "keep-alive", "transfer-encoding", "content-encoding", "content-length", "set-cookie", "server",
]);

function apiBaseUrl(): string {
  return process.env.API_INTERNAL_URL ?? "http://localhost:5080";
}

function problem(status: number, title: string, detail: string, code: string): Response {
  return Response.json(
    { status, title, detail, code },
    { status, headers: { "content-type": "application/problem+json", "cache-control": "no-store" } },
  );
}

async function proxy(request: NextRequest, ctx: RouteContext<"/api/admin/[...path]">): Promise<Response> {
  const { path } = await ctx.params;
  if (path.some((segment) => segment === "." || segment === ".." || segment.length === 0)) {
    return problem(400, "Geçersiz istek", "Geçersiz adres.", "bad_request");
  }

  const target = new URL(`/api/admin/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`, apiBaseUrl());
  const headers = new Headers();
  for (const name of FORWARDED_REQUEST_HEADERS) {
    const value = request.headers.get(name);
    if (value) headers.set(name, value);
  }
  const forwarded = request.headers.get("x-forwarded-for")?.split(",")[0]?.trim();
  if (forwarded) headers.set("x-forwarded-for", forwarded);
  headers.set("x-forwarded-proto", request.nextUrl.protocol.replace(":", ""));

  const hasBody = request.method !== "GET" && request.method !== "HEAD";
  const init: RequestInit & { duplex?: "half" } = {
    method: request.method,
    headers,
    redirect: "manual",
    cache: "no-store",
    body: hasBody ? request.body : undefined,
    duplex: hasBody ? "half" : undefined,
  };

  let upstream: Response;
  try {
    upstream = await fetch(target, init);
  } catch {
    return problem(503, "Servis kullanılamıyor", "Sunucuya şu anda ulaşılamıyor.", "api_unreachable");
  }

  const responseHeaders = new Headers();
  upstream.headers.forEach((value, key) => {
    if (!DROPPED_RESPONSE_HEADERS.has(key.toLowerCase())) responseHeaders.set(key, value);
  });
  for (const cookie of upstream.headers.getSetCookie()) responseHeaders.append("set-cookie", cookie);
  return new Response(upstream.body, { status: upstream.status, headers: responseHeaders });
}

export const GET = proxy;
export const POST = proxy;
export const PUT = proxy;
export const PATCH = proxy;
export const DELETE = proxy;
