# Dağıtım kararı: VPS + Caddy mi, yönetilen platform mu?

Durum: **karar verilmedi.** Bu belge kararı verecek kişinin ölçütlerini ve her ölçütte iki seçeneği
karşılaştırır. Fiyatlar burada bilinçli olarak yazılmadı: sağlayıcı fiyatları sık değişir. Karar günü
aşağıdaki "Fiyat çalışması" tablosu güncel liste fiyatlarıyla doldurulmalıdır.

## Ne dağıtılıyor?

Compose dosyası (`devops/compose.yaml`) production'ın neye ihtiyaç duyduğunu gösterir:

| Bileşen | Durum bilgisi | Dışarıya açık mı? | Not |
| --- | --- | --- | --- |
| `frontend` (Next.js standalone) | Durumsuz | **Evet** (tek giriş noktası) | `/api/*` isteklerini API'ye iletir |
| `api` (ASP.NET Core) | Durumsuz (oturumlar ve Data Protection anahtarları DB'de) | Hayır | Keycloak'a backchannel ile gider |
| `worker` | Durumsuz | Hayır | Outbox, özet e-posta, saklama süreleri |
| `keycloak` | Durumsuz (veri PostgreSQL'de) | **Evet** (giriş ekranları) | Ayrı alt alan adı önerilir: `giris.<alan>` |
| PostgreSQL 17 + PostGIS 3.5 | **Durumlu** | Hayır | Uygulama ve Keycloak için iki ayrı veritabanı |
| S3 uyumlu nesne deposu | **Durumlu** | Hayır | Fotoğraflar; yalnız API erişir |
| SMTP | Dış hizmet | — | Resend / Postmark / SES (README) |

İki bileşen internete açılır (frontend ve Keycloak). Durumlu iki bileşen (PostgreSQL, nesne deposu) yedek ister.

## Seçenekler

- **A. VPS + Caddy:** Tek (veya iki) sanal sunucu, Docker Compose, önde Caddy. Caddy TLS sertifikalarını
  otomatik alır ve `X-Forwarded-For` başlığını kendisi yazar.
- **B. Yönetilen platform:** Konteynerleri çalıştıran bir PaaS (ör. Fly.io, Render, Railway, Azure Container
  Apps, Google Cloud Run) + yönetilen PostgreSQL + yönetilen nesne deposu. PostGIS desteği sağlayıcıya göre
  değişir ve **ön koşuldur**.

## Ölçütler

### 1. Maliyet

| | A. VPS + Caddy | B. Yönetilen platform |
| --- | --- | --- |
| Hesaplama | Sabit aylık ücret; tüm servisler aynı makinede | Servis başına ücret; boşta ölçeklenen servisler ucuzlar, Keycloak ve worker sürekli açık kalır |
| Veritabanı | VPS içinde (ek ücret yok, işletme yükü var) | Yönetilen PostgreSQL ayrı ücretlendirilir; PostGIS destekleyen plan gerekir |
| Nesne deposu | MinIO VPS diskinde ya da harici S3 uyumlu depo | Sağlayıcının nesne deposu |
| Gizli maliyet | Yönetici emeği: güncellemeler, izleme, yedek testleri | Çıkış trafiği (fotoğraflar API üzerinden akar), servis sayısı arttıkça büyüyen fatura |

Bellek ihtiyacı belirleyicidir: Keycloak (JVM) tek başına yaklaşık 0,75–1 GB, PostgreSQL ve .NET servisleri
de kendi paylarını ister. Bu yüzden A seçeneğinde **en az 4 GB RAM**'li bir sunucu planlanmalı; B'de ise
Keycloak'un sürekli açık bir örneği ayrı kalem olarak hesaplanmalıdır.

### 2. TLS

| | A | B |
| --- | --- | --- |
| Sertifika | Caddy, Let's Encrypt ile otomatik alır ve yeniler | Platform otomatik yönetir |
| İç trafik | Docker ağı içinde düz HTTP (makine dışına çıkmaz) | Platformun iç ağı; sağlayıcıya göre şifreli |
| Uygulama ayarları | `Auth:SecureCookies=true`, `Http:RequireHttps=true` (varsayılan), Keycloak'ta `KC_PROXY_HEADERS=xforwarded`, `KC_HOSTNAME=https://giris.<alan>` | Aynı |

İki seçenekte de iş yükü benzerdir. A'da 80/443 portları ve DNS kayıtları elle açılır.

### 3. İstemci IP'si ve `X-Forwarded-For` güvenliği

Uygulama IP başına rate limit uygular (anonim ihbar ve "bir hayvan gördüm" araması). README'deki
[Bilinen sınırlar](../README.md#bilinen-sınırlar) bölümü sorunu anlatır: başlığı istemci yazabilir.
Güvenli zincir şudur: **en dıştaki proxy başlığı ezer**, içerideki hiçbir katman istemcinin yazdığına güvenmez.

| | A. VPS + Caddy | B. Yönetilen platform |
| --- | --- | --- |
| Başlığı kim yazar? | Caddy `reverse_proxy` gelen `X-Forwarded-For`'u **yalnız** `trusted_proxies` tanımlıysa korur; tanımlı değilse gerçek istemci IP'siyle değiştirir. Varsayılan davranış güvenlidir. | Platformun kenar proxy'si. Bazıları başlığa **ekler** (istemcinin yazdığı değer en solda kalır), bazıları ayrı bir başlık kullanır (ör. `Fly-Client-IP`, `CF-Connecting-IP`). |
| Frontend proxy'sinde | `X-Forwarded-For`'un ilk değeri doğrudur (bugünkü kod) | Sağlayıcıya göre "ilk değer" yanlış olabilir; ya sağlayıcıya özel başlık ya da "sağdan N'inci değer" okunmalı. Kod değişikliği gerekebilir. |
| Doğrulama | Sahte başlıkla istek → API log'unda gerçek IP görülmeli | Aynı test; sağlayıcı belgesiyle birlikte |

Vaka başına ihbar tavanı IP'den bağımsızdır ve iki seçenekte de ikinci savunma hattıdır.

### 4. Yedekleme ve geri dönüş

| | A | B |
| --- | --- | --- |
| PostgreSQL | `pg_dump` (iki veritabanı: `patiiz`, `keycloak`) zamanlanmış görevle harici depoya; PITR için WAL arşivleme (ör. pgBackRest) ayrıca kurulur | Otomatik günlük yedek ve çoğu planda PITR hazır |
| Fotoğraflar | MinIO bucket'ı harici bir S3'e `mc mirror`; ya da baştan harici S3 kullanılır | Sağlayıcının sürümleme/çoğaltma özellikleri |
| Geri yükleme testi | Elle ve düzenli yapılmalı (yapılmayan yedek yok sayılır) | Yine yapılmalı, ama araç hazır |
| KVKK | Yedekte silinmiş hesap verisi kalır: yedek saklama süresi aydınlatma metnine yazılmalı (örn. 30 gün) | Aynı |

### 5. Dağıtık rate limit

Rate limit sayaçları bellek içindedir ([Bilinen sınırlar](../README.md#bilinen-sınırlar)). Tek API örneğinde sorun yoktur.

- **A** doğal olarak tek örnektir: ek iş yok.
- **B**'de platform otomatik ölçeklerse (2+ API örneği) limitler örnek sayısıyla çarpılır. Ya API en fazla
  1 örneğe sabitlenmeli ya da Redis tabanlı bir limiter eklenmelidir (yeni bileşen, yeni maliyet).

Keycloak'un kaba kuvvet koruması veritabanında tutulduğu için örnek sayısından etkilenmez.

### 6. İşletme yükü

| | A | B |
| --- | --- | --- |
| İşletim sistemi güncellemeleri | Sizde (unattended-upgrades) | Platformda |
| İzleme ve uyarı | Kurulmalı (en azından sağlık uçlarına dış kontrol) | Temel metrikler hazır |
| Dağıtım | `docker compose pull && up -d` (kısa kesinti) ya da CI'dan SSH | Git push / imaj push ile sıfır kesintili |
| Migration | Bundle'ı API'den önce çalıştıran bir adım (README) | Aynı; platformun "release command" özelliği varsa orada |

## Karar tablosu

Her ölçüte 1–3 arası ağırlık verin, seçenekleri 1–5 arası puanlayın.

| Ölçüt | Ağırlık | A. VPS + Caddy | B. Yönetilen platform |
| --- | --- | --- | --- |
| Aylık maliyet (fiyat çalışmasından) | | | |
| TLS | | | |
| XFF güvenliği (kod değişikliği gerekmeden) | | | |
| Yedekleme ve geri yükleme | | | |
| Dağıtık rate limit ihtiyacı | | | |
| İşletme yükü (ekip kapasitesi) | | | |
| **Toplam** | | | |

### Fiyat çalışması (karar günü doldurulacak)

| Kalem | A: sağlayıcı / plan / aylık | B: sağlayıcı / plan / aylık |
| --- | --- | --- |
| Hesaplama (≥ 4 GB RAM toplam) | | |
| PostgreSQL + PostGIS | (VPS içinde) | |
| Nesne deposu (ilk yıl için tahmini GB) | | |
| Yedek depolama | | |
| Çıkış trafiği | | |
| E-posta (SMTP) | | |

## Ön değerlendirme

Trafik düşük ve ekip küçükken **A** daha az bileşenle, öngörülebilir maliyetle ve XFF konusunda varsayılan
olarak güvenli bir zincirle başlar; karşılığında yedek ve güncelleme sorumluluğunu üstlenir. Yedek/PITR'ı
kendiniz kurmak istemiyorsanız ya da kesintisiz dağıtım şartsa **B** öne çıkar; o durumda PostGIS desteği,
istemci IP başlığı ve API örnek sayısı sağlayıcı seçilmeden önce doğrulanmalıdır.

Seçenek ne olursa olsun yayından önce: veri sorumlusu bilgileri (aydınlatma metni), yedek saklama süresi,
Keycloak yönetici hesabının ayrı ve güçlü parolası, `.env` içindeki tüm `change-me` değerlerinin değiştirilmesi
ve `MODERATOR_EMAIL` / `MODERATOR_PASSWORD` değerlerinin boş bırakılması (moderatörler yönetim konsolundan atanır) gerekir.
