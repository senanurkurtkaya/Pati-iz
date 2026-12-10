import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { registerUrl } from "@/lib/auth";

export const metadata: Metadata = { title: "Kayıt", robots: { index: false, follow: false } };

/** Kayıt Keycloak ekranında yapılır (e-posta doğrulaması ve şifre kuralları orada). */
export default function RegisterPage({ searchParams }: PageProps<"/kayit">) {
  return (
    <Suspense fallback={null}>
      <RegisterRedirect searchParams={searchParams} />
    </Suspense>
  );
}

async function RegisterRedirect({ searchParams }: { searchParams: PageProps<"/kayit">["searchParams"] }): Promise<never> {
  const next = (await searchParams).next;
  redirect(registerUrl(Array.isArray(next) ? next[0] : next));
}
