import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { Alert, Card } from "@/components/ui";
import { loginUrl, registerUrl } from "@/lib/auth";

export const metadata: Metadata = { title: "Giriş", robots: { index: false, follow: false } };

function first(value: string | string[] | undefined): string | undefined {
  return Array.isArray(value) ? value[0] : value;
}

/**
 * Giriş Keycloak ekranında yapılır; bu sayfa oraya yönlendirir. Keycloak'tan hata ile dönülürse
 * (iptal, doğrulanmamış e-posta, süresi geçmiş akış) API kullanıcıyı buraya `?hata=1` ile gönderir.
 */
export default function LoginPage({ searchParams }: PageProps<"/giris">) {
  return (
    <Suspense fallback={null}>
      <LoginRedirect searchParams={searchParams} />
    </Suspense>
  );
}

async function LoginRedirect({ searchParams }: { searchParams: PageProps<"/giris">["searchParams"] }) {
  const query = await searchParams;
  const next = first(query.next);
  if (first(query.hata) !== "1") redirect(loginUrl(next));

  return (
    <Card className="mx-auto max-w-md">
      <h1 className="text-2xl font-bold text-stone-900">Giriş yapılamadı</h1>
      <div className="mt-3">
        <Alert>
          Giriş tamamlanamadı. E-posta adresinizi doğruladıysanız tekrar deneyin; doğrulama bağlantısı gelen
          kutunuzda (veya gereksiz klasöründe) olabilir.
        </Alert>
      </div>
      <div className="mt-4 flex flex-wrap gap-3 text-sm">
        <a href={loginUrl(next)} className="rounded-lg bg-amber-700 px-4 py-2 font-semibold text-white hover:bg-amber-800">
          Tekrar dene
        </a>
        <a href={registerUrl(next)} className="rounded-lg px-4 py-2 font-medium text-stone-700 hover:bg-stone-100">
          Hesap oluştur
        </a>
      </div>
    </Card>
  );
}
