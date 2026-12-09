"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Alert, Button, Card, Field, TextInput } from "@/components/ui";
import { ApiError } from "@/lib/api";
import { useAuth } from "./AuthProvider";

/** Yalnız uygulama içi yollara dönülür (açık yönlendirme yok). */
function safeNextPath(): string {
  const next = new URLSearchParams(window.location.search).get("next");
  return next && next.startsWith("/") && !next.startsWith("//") ? next : "/panel/vakalar";
}

export function AuthForm({ mode }: { mode: "login" | "register" }) {
  const { login, register } = useAuth();
  const router = useRouter();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  const isLogin = mode === "login";

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    try {
      if (isLogin) await login(email, password);
      else await register(email, password);
      router.replace(safeNextPath());
    } catch (e) {
      if (e instanceof ApiError) {
        setFieldErrors(e.fieldErrors);
        setError(Object.keys(e.fieldErrors).length > 0 ? "Lütfen işaretli alanları düzeltin." : e.message);
      } else {
        setError("Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.");
      }
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card className="mx-auto w-full max-w-md">
      <h1 className="text-2xl font-bold text-stone-900">{isLogin ? "Giriş yap" : "Hesap oluştur"}</h1>
      <p className="mt-1 text-sm text-stone-600">
        {isLogin
          ? "Kayıp ilanlarınızı ve gelen ihbarları yönetmek için giriş yapın."
          : "Kayıp ilanı açmak için bir hesap oluşturun. İhbar bırakanların hesap açması gerekmez."}
      </p>

      <form onSubmit={onSubmit} className="mt-6 flex flex-col gap-4" noValidate>
        {error && <Alert>{error}</Alert>}
        <Field label="E-posta" htmlFor="email" error={fieldErrors.email}>
          <TextInput
            id="email"
            type="email"
            autoComplete="email"
            required
            value={email}
            aria-invalid={Boolean(fieldErrors.email)}
            onChange={(e) => setEmail(e.target.value)}
          />
        </Field>
        <Field
          label="Şifre"
          htmlFor="password"
          hint={isLogin ? undefined : "En az 8 karakter, en az bir rakam ve bir küçük harf."}
          error={fieldErrors.password}
        >
          <TextInput
            id="password"
            type="password"
            autoComplete={isLogin ? "current-password" : "new-password"}
            required
            minLength={isLogin ? undefined : 8}
            value={password}
            aria-invalid={Boolean(fieldErrors.password)}
            onChange={(e) => setPassword(e.target.value)}
          />
        </Field>
        <Button type="submit" busy={busy}>
          {isLogin ? "Giriş yap" : "Kayıt ol"}
        </Button>
      </form>

      <p className="mt-6 text-center text-sm text-stone-600">
        {isLogin ? "Hesabınız yok mu? " : "Zaten hesabınız var mı? "}
        <Link className="font-semibold text-amber-700 underline" href={isLogin ? "/kayit" : "/giris"}>
          {isLogin ? "Kayıt olun" : "Giriş yapın"}
        </Link>
      </p>
    </Card>
  );
}
