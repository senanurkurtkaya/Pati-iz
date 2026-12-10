import type { Metadata } from "next";
import { Alert, Card } from "@/components/ui";

export const metadata: Metadata = { title: "Aydınlatma Metni" };

/**
 * KVKK m.10 kapsamında aydınlatma metni. Portfolyo projesi için hazırlanmış bir şablondur;
 * gerçek bir yayında veri sorumlusunun kimliği ve başvuru kanalları doldurulmalıdır.
 */
export default function PrivacyNoticePage() {
  return (
    <Card className="mx-auto max-w-3xl">
      <article className="prose-sm flex flex-col gap-4 text-stone-800 [&_h2]:mt-2 [&_h2]:text-lg [&_h2]:font-semibold [&_h2]:text-stone-900 [&_li]:ml-5 [&_li]:list-disc">
        <header>
          <h1 className="text-2xl font-bold text-stone-900">Kişisel Verilerin Korunması Aydınlatma Metni</h1>
          <p className="mt-1 text-sm text-stone-600">6698 sayılı Kişisel Verilerin Korunması Kanunu (KVKK) kapsamında</p>
        </header>

        <Alert tone="info">
          Pati İz bir portfolyo projesidir. Bu metin, gerçek bir yayında kullanılacak aydınlatma metninin yapısını
          gösterir; veri sorumlusu bilgileri yayına alınmadan önce tamamlanmalıdır.
        </Alert>

        <section>
          <h2>Veri sorumlusu</h2>
          <p>Pati İz hizmetini işleten kişi veya kuruluş (yayında unvan ve iletişim adresi burada yer alır).</p>
        </section>

        <section>
          <h2>Hangi verileri işliyoruz?</h2>
          <ul>
            <li><strong>Hesap sahipleri:</strong> e-posta adresi ve doğrulanma durumu, hesabın oluşturulma ve son giriş zamanı. Giriş, kayıt ve şifre işlemleri kimlik sunucumuzda (Keycloak) yapılır; şifrenin yalnızca geri döndürülemez özeti orada saklanır.</li>
            <li><strong>Kayıp ilanları:</strong> hayvanın adı, türü, açıklaması, fotoğrafı, son görüldüğü zaman, semt/mahalle ve haritada seçilen konum. İsteğe bağlı olarak, yalnız açık rızanızla, bulan kişilerin size ulaşması için telefon numaranız ve/veya e-posta adresiniz. İlanın kaç kez görüntülendiği (kim tarafından görüntülendiği değil) sayılır.</li>
            <li><strong>İlan bildirimleri:</strong> ziyaretçilerin bir ilanı moderatörlere bildirirken seçtiği neden ve isteğe bağlı açıklama. Bildirenin kimliği, IP adresi veya iletişim bilgisi kaydedilmez. Moderatörlerin işlemleri (ilanı kaldırma, geri alma, bildirimi kapatma) hangi moderatör hesabıyla yapıldığıyla birlikte kaydedilir.</li>
            <li><strong>İhbarlar:</strong> görülme zamanı ve konumu, açıklama, isteğe bağlı fotoğraf ve yalnız açık rızanızla verdiğiniz telefon numarası veya e-posta adresi.</li>
            <li><strong>Teknik veriler:</strong> kötüye kullanımı önlemek için IP adresi (istek sınırlama amacıyla kısa süre bellekte tutulur) , oturum çerezi ve sunucu tarafındaki oturum kaydı (14 gün kullanılmazsa sona erer ve silinir). Kimlik sunucusu, art arda hatalı şifre denemelerini geçici kilitleme için kaydeder.</li>
          </ul>
        </section>

        <section>
          <h2>Amaçlar ve hukuki sebepler</h2>
          <ul>
            <li>Hesabın oluşturulması ve ilanların yayınlanması: sözleşmenin kurulması ve ifası (KVKK m.5/2-c).</li>
            <li>İhbarın ilan sahibine iletilmesi ve yeni ihbar bildirimi e-postaları: aynı hukuki sebep ve meşru menfaat (m.5/2-f).</li>
            <li>İhbarcının iletişim bilgisinin ilan sahibiyle paylaşılması: açık rıza (m.5/1). Bu alan isteğe bağlıdır.</li>
            <li>İlan sahibinin telefon/e-posta bilgisinin ilan sayfasında herkese gösterilmesi: açık rıza (m.5/1). Bu alan isteğe bağlıdır; bilgiyi panelden silerek rızanızı istediğiniz an geri alabilirsiniz.</li>
            <li>Sahte veya uygunsuz ilanların incelenip kaldırılması (moderasyon) ve uzun süre güncellenmeyen ilanlar için hatırlatma e-postası: meşru menfaat (m.5/2-f).</li>
            <li>Güvenlik, istek sınırlama ve kötüye kullanımın önlenmesi: meşru menfaat (m.5/2-f).</li>
          </ul>
        </section>

        <section>
          <h2>Kimler görür?</h2>
          <ul>
            <li>&quot;Bir hayvan gördüm&quot; aramasında yalnız ilanın herkese açık bilgileri ve yuvarlanmış mesafe (0,5 km) görünür; aramada seçtiğiniz konum kaydedilmez.</li>
            <li>Herkese açık ilan sayfasında hayvanın bilgileri, semt/mahalle, yaklaşık bölge (yaklaşık 750 m) ve görüntülenme sayısı görünür. Ev adresi, hesap e-postanız ve tam konum gösterilmez. İletişim bilgisi paylaştıysanız, ziyaretçi &quot;İletişim bilgisini göster&quot; düğmesine bastığında görünür (sayfaya gömülmez; otomatik toplamayı zorlaştırmak için sınırlıdır).</li>
            <li>Açık ilanlar &quot;Kayıp ilanları&quot; listesinde (fotoğraf, ad, tür, semt/mahalle, son görülme zamanı) herkese görünür. İlan sahibi ilanını listeden çıkarabilir; bu durumda ilan yalnız bağlantıyla açılır.</li>
            <li>Yetkili moderatörler, ilanın herkese açık bilgilerini, paylaşılmışsa iletişim bilgisini ve ilana gelen bildirimleri görür; tam konumu ve ihbar ayrıntılarını görmez.</li>
            <li>İhbarların tam konumu, fotoğrafı ve ihbarcının iletişim bilgisi yalnız ilgili ilanın sahibine gösterilir.</li>
            <li>Veriler barındırma, nesne depolama ve e-posta gönderimi için hizmet aldığımız altyapı sağlayıcılarına aktarılabilir.</li>
          </ul>
        </section>

        <section>
          <h2>Saklama süreleri</h2>
          <ul>
            <li>İhbarcının ve ilan sahibinin iletişim bilgisi, ilan kapandıktan, arşivlendikten veya kaldırıldıktan 30 gün sonra otomatik silinir. Kapanan ilanda iletişim bilgisi artık gösterilmez.</li>
            <li>90 gün boyunca &quot;hâlâ arıyorum&quot; onayı verilmeyen ilanlar arşivlenir (60. günde hatırlatma e-postası gönderilir); arşivdeki ilan listede ve aramada görünmez, sahibi yeniden açabilir.</li>
            <li>İhbar fotoğrafları ve tam konumları, ilan kapandıktan 90 gün sonra otomatik silinir.</li>
            <li>Hesabınızı sildiğinizde ilanlarınız, bu ilanlara gelen ihbarlar, tüm fotoğraflar ve oturumlarınız hemen; kimlik sunucusundaki hesabınız da hemen ya da (geçici bir arıza olursa) otomatik yeniden denemeyle kısa süre içinde silinir.</li>
            <li>Fotoğraflardaki konum (GPS) ve cihaz bilgileri yükleme sırasında silinir.</li>
          </ul>
        </section>

        <section>
          <h2>Haklarınız (KVKK m.11)</h2>
          <p>
            Verilerinizin işlenip işlenmediğini öğrenme, bilgi talep etme, düzeltilmesini veya silinmesini isteme,
            işlemeye itiraz etme ve zararın giderilmesini talep etme haklarına sahipsiniz. Hesabınızı{" "}
            <strong>Hesabım → Hesabımı sil</strong> bölümünden kendiniz silebilirsiniz. Diğer talepler için veri
            sorumlusunun iletişim adresine başvurabilirsiniz.
          </p>
        </section>
      </article>
    </Card>
  );
}

