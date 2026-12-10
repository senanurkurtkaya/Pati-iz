"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { Alert, Button, Card } from "@/components/ui";
import { useAuth } from "@/features/auth/AuthProvider";
import { ApiError } from "@/lib/api";
import { loginUrl } from "@/lib/auth";

/**
 * Hesap bilgisi ve KVKK "hesabımı sil" akışı. Şifre bu uygulamada değil Keycloak'tadır: son birkaç
 * dakikada giriş yapılmadıysa API silmeyi reddeder ve kullanıcı Keycloak'ta kimliğini yeniden doğrular.
 */
export function AccountSettings() {
  const { state, deleteAccount } = useAuth();
  const [understood, setUnderstood] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [needsReauth, setNeedsReauth] = useState(false);

  async function onDelete(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setNeedsReauth(false);
    if (!understood) {
      setError("Devam etmek için silme işleminin geri alınamayacağını onaylayın.");
      return;
    }
    setBusy(true);
    try {
      await deleteAccount();
      // Tam sayfa yükleme: panel korumasının giriş yönlendirmesiyle yarışmasın, istemci durumu sıfırlansın.
      // eslint-disable-next-line @next/next/no-location-assign-relative-destination -- bilinçli tam yükleme
      window.location.assign("/?hesap-silindi=1");
    } catch (e) {
      if (e instanceof ApiError && e.code === "reauthentication_required") setNeedsReauth(true);
      else setError(e instanceof ApiError ? e.message : "Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.");
      setBusy(false);
    }
  }

  return (
    <div className="flex flex-col gap-4">
      <Card>
        <h1 className="text-2xl font-bold text-stone-900">Hesabım</h1>
        {state.status === "authenticated" && (
          <p className="mt-2 text-stone-700">
            E-posta: <span className="font-medium">{state.user.email}</span>
          </p>
        )}
        <p className="mt-2 text-sm text-stone-600">
          Şifrenizi giriş ekranındaki &quot;Şifremi unuttum&quot; bağlantısıyla değiştirebilirsiniz. Verilerinizin nasıl
          işlendiğini{" "}
          <Link href="/aydinlatma" className="font-semibold text-amber-700 underline">Aydınlatma Metni</Link>
          {" "}açıklar. İhbar bildirimlerini her ilanın kendi sayfasından açıp kapatabilirsiniz.
        </p>
      </Card>

      <Card>
        <h2 className="text-lg font-semibold text-red-800">Hesabımı sil</h2>
        <p className="mt-1 text-sm text-stone-700">
          Hesabınız, tüm ilanlarınız, bu ilanlara gelen ihbarlar ve fotoğraflar kalıcı olarak silinir. Paylaştığınız
          bağlantılar çalışmaz hâle gelir. Bu işlem geri alınamaz.
        </p>
        <form onSubmit={onDelete} className="mt-4 flex flex-col gap-4" noValidate>
          {error && <Alert>{error}</Alert>}
          {needsReauth && (
            <Alert tone="info">
              Güvenliğiniz için hesabı silmeden önce şifrenizle yeniden giriş yapmanız gerekiyor.{" "}
              <a href={loginUrl("/panel/hesap", { reauth: true })} className="font-semibold underline">
                Kimliğimi doğrula
              </a>
              , ardından silme işlemini 5 dakika içinde tamamlayın.
            </Alert>
          )}
          <label className="flex items-start gap-2 text-sm text-stone-800">
            <input
              type="checkbox"
              className="mt-1 accent-red-700"
              checked={understood}
              onChange={(e) => setUnderstood(e.target.checked)}
            />
            Hesabımın ve tüm verilerimin kalıcı olarak silineceğini anladım.
          </label>
          <Button type="submit" variant="danger" busy={busy} disabled={!understood}>
            Hesabımı kalıcı olarak sil
          </Button>
        </form>
      </Card>
    </div>
  );
}
