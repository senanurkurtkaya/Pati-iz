import type { NextRequest } from "next/server";

/**
 * Aynı-origin API proxy'si: tarayıcı yalnız frontend'i görür, /api/* istekleri sunucu tarafında
 * API_INTERNAL_URL'e (Docker'da http://api:8080) iletilir. Adres build sırasında değil,
 * çalışma anında okunur; aynı imaj farklı ortamlarda kullanılabilir.
 *
 * Çerezler (oturum + antiforgery) ve X-XSRF-TOKEN başlığı olduğu gibi taşınır.
 * Gövde akış olarak iletilir; boyut sınırlarını API uygular.
 */

const FORWARDED_REQUEST_HEADERS = [
  "accept",
  "accept-language",
  "content-type",
  "content-length",
  "cookie",
  "x-xsrf-token",
  "user-agent",
];

const DROPPED_RESPONSE_HEADERS = new Set([
  "connection",
  "keep-alive",
  "transfer-encoding",
  "content-encoding", // fetch gövdeyi zaten açtı
  "content-length",
  "set-cookie", // aşağıda tek tek eklenir
  "server",
]);

function apiBaseUrl(): string {
  return process.env.API_INTERNAL_URL ?? "http://localhost:5080";
}

/**
 * İstemci IP'si: en dıştaki güvenilir ters proxy'nin yazdığı X-Forwarded-For'un ilk değeri.
 * Next.js, başlık yoksa soket adresini yazar. Frontend doğrudan internete açıksa bu değer
 * sahtelenebilir; production'da önde X-Forwarded-For'u ezen bir ters proxy olmalıdır (README).
 */
function clientIp(request: NextRequest): string | null {
  const forwarded = request.headers.get("x-forwarded-for");
  return forwarded?.split(",")[0]?.trim() || null;
}

function problem(status: number, title: string, detail: string, code: string): Response {
  return Response.json(
    { status, title, detail, code },
    { status, headers: { "content-type": "application/problem+json", "cache-control": "no-store" } },
  );
}

async function proxy(request: NextRequest, ctx: RouteContext<"/api/[...path]">): Promise<Response> {
  const { path } = await ctx.params;
  if (path.some((segment) => segment === "." || segment === ".." || segment.length === 0)) {
    return problem(400, "Geçersiz istek", "Geçersiz adres.", "bad_request");
  }

  const target = new URL(`/api/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`, apiBaseUrl());

  const headers = new Headers();
  for (const name of FORWARDED_REQUEST_HEADERS) {
    const value = request.headers.get(name);
    if (value) headers.set(name, value);
  }
  const ip = clientIp(request);
  if (ip) headers.set("x-forwarded-for", ip);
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
    return problem(
      503,
      "Servis kullanılamıyor",
      "Sunucuya şu anda ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.",
      "api_unreachable",
    );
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
export const PATCH = proxy;
export const PUT = proxy;
export const DELETE = proxy;
