/**
 * Giriş ve kayıt Keycloak ekranlarında yapılır. API (BFF) yetkilendirme akışını başlatır, dönüşte
 * HttpOnly oturum çerezini yazar; token'lar tarayıcıya hiç gelmez. Bu adresler tam sayfa gezinmeyle açılır.
 */

/** Yalnızca site içi yollar; API de ayrıca doğrular. */
function safeReturnPath(path: string | null | undefined): string {
  return path && path.startsWith("/") && !path.startsWith("//") && !path.startsWith("/\\") ? path : "/panel/vakalar";
}

export function loginUrl(returnPath?: string | null, options: { reauth?: boolean } = {}): string {
  const params = new URLSearchParams({ returnUrl: safeReturnPath(returnPath) });
  if (options.reauth) params.set("reauth", "true");
  return `/api/auth/login?${params}`;
}

export function registerUrl(returnPath?: string | null): string {
  return `/api/auth/register?${new URLSearchParams({ returnUrl: safeReturnPath(returnPath) })}`;
}
