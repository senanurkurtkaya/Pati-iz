# Pati İz

[![CI](https://github.com/senanurkurtkaya/Pati-iz/actions/workflows/ci.yml/badge.svg)](https://github.com/senanurkurtkaya/Pati-iz/actions/workflows/ci.yml)

Kaybolan kedi ve köpeklerin aranması için vaka ve ihbar platformu. Hayvan sahibi bir kayıp ilanı açar ve
paylaşım bağlantısını WhatsApp'ta yayar. Hayvanı gören kişi hesap açmadan zaman, konum, açıklama ve isteğe
bağlı fotoğrafla ihbar bırakır. Sahip ihbarları panelinde inceler. Hayvan bulunduğunda vakayı kapatır;
bunun ardından herkese açık sayfa durumu gösterir ve yeni ihbar almaz.

## İçindekiler

- [Teknolojiler ve sürüm kararları](#teknolojiler-ve-sürüm-kararları)
- [Proje yapısı](#proje-yapısı)
- [Hızlı başlangıç (Docker Compose)](#hızlı-başlangıç-docker-compose)
- [Compose olmadan geliştirme](#compose-olmadan-geliştirme)
- [Veritabanı migration'ları](#veritabanı-migrationları)
- [Testler ve doğrulama](#testler-ve-doğrulama)
- [CI](#ci)
- [Örnek demo akışı](#örnek-demo-akışı)
- [Mimari kararlar](#mimari-kararlar)
- [Arka plan işleri: outbox ve worker](#arka-plan-işleri-outbox-ve-worker)
- [E-posta ve ihbar bildirimleri](#e-posta-ve-ihbar-bildirimleri)
- [Kimlik: Keycloak ve BFF](#kimlik-keycloak-ve-bff)
- [Aday vaka sıralaması (PostGIS)](#aday-vaka-sıralaması-postgis)
- [İlan sahibinin kontrolleri ve yaşam döngüsü](#ilan-sahibinin-kontrolleri-ve-yaşam-döngüsü)
- [Moderasyon ve yönetim portalı](#moderasyon-ve-yönetim-portalı)
- [Erişilebilirlik](#erişilebilirlik)
- [Gizlilik, saklama süreleri ve KVKK](#gizlilik-saklama-süreleri-ve-kvkk)
- [Fotoğraf depolama ve erişim kararı](#fotoğraf-depolama-ve-erişim-kararı)
- [API uçları](#api-uçları)
- [Bilinen sınırlar](#bilinen-sınırlar)
- [Sonraki sürümler](#sonraki-sürümler)

## Teknolojiler ve sürüm kararları

| Alan | Seçim | Not |
| --- | --- | --- |
| Backend | .NET 10 (LTS), ASP.NET Core Web API (controller'lar) | `global.json`: 10.0.100 tabanı, `latestFeature` ileri sarma |
| ORM | EF Core **10.0.16** | EF Core 11 yayımlandı, ancak .NET 10 LTS hedefi nedeniyle 10.x seçildi |
| PostgreSQL sağlayıcısı | Npgsql.EntityFrameworkCore.PostgreSQL **10.0.4** (+ NetTopologySuite eklentisi) | EF Core ile aynı ana sürüm (10) |
| Adlandırma | EFCore.NamingConventions 10.0.1 | Tablo ve sütunlar snake_case |
| Veritabanı | `postgis/postgis:17-3.5` | PostgreSQL 17 + PostGIS 3.5 |
| Kimlik | Keycloak **26.8.2** (`quay.io/keycloak/keycloak`), API'de OpenID Connect 10.0.16 (BFF) | Token'lar tarayıcıya gitmez; HttpOnly cookie + DB'de oturum kaydı |
| Nesne depolama | MinIO (S3 uyumlu), AWSSDK.S3 4.1.4.2 | Özel bucket |
| MinIO imajı | `cgr.dev/chainguard/minio` (digest ile sabit) | Resmî `minio/minio` imajları artık Docker Hub ve Quay'de yayınlanmıyor (pull reddediliyor). Chainguard imajı upstream kaynaktan derleniyor ve `mc` istemcisini de içeriyor |
| Görsel işleme | SkiaSharp 4.159.0 (MIT) + `NativeAssets.Linux.NoDependencies` | ImageSharp 3.1.x'te bilinen güvenlik açıkları var; 3.2+ ve 4.x ise derlemede lisans anahtarı istiyor |
| Frontend | Next.js **16.5.1** (App Router, Cache Components açık), React 19.3, TypeScript, Tailwind CSS 4.3 | `output: "standalone"` |
| Harita | Leaflet 1.9.4 + react-leaflet 5.0.0, OpenStreetMap karoları | Atıf haritada ve sayfa altında görünür |
| E-posta | MailKit 5.1.0 (SMTP) | Sağlayıcı yalnız yapılandırmayla seçilir |
| Yerel e-posta | `axllent/mailpit:v1.34.1` | Gönderilen tüm e-postaları yakalar, web arayüzü sunar |
| Testler | xUnit 2.9, WebApplicationFactory, Testcontainers 4.17, FakeTimeProvider | Gerçek PostGIS, MinIO ve Keycloak konteynerleri |

Geliştirme makinesinde doğrulanan araçlar: .NET SDK 10.0.405, Node.js 20.20 (Docker imajında 22),
npm 10.8, Docker 29.6, Compose v5.3.

## Proje yapısı

```
pati-iz/
  .github/workflows/ci.yml       # Backend + frontend + compose doğrulaması
  backend/
    PatiIz.sln
    Directory.Build.props        # net10.0, nullable, uyarılar hata
    global.json
    .config/dotnet-tools.json    # dotnet-ef 10.0.16 (yerel araç)
    Dockerfile
    src/
      PatiIz.Domain/             # Varlıklar, durumlar, iş kuralları (SearchCase, Sighting, MediaAsset, GeoLocation)
      PatiIz.Application/        # Kullanım senaryoları: CaseService, SightingService, MediaUploadCoordinator
      PatiIz.Infrastructure/     # EF Core + PostGIS, Keycloak Admin API adaptörü, S3/MinIO, SkiaSharp, migration'lar
      PatiIz.Api/                # Controller'lar, auth/CSRF, ProblemDetails, rate limiting, composition root
      PatiIz.Worker/             # Outbox işleyici (e-posta, depo silme) + saklama ve eski ilan (hatırlatma/arşiv) zamanlayıcısı
    tests/
      PatiIz.UnitTests/          # Domain kuralları, görsel doğrulama/EXIF, yükleme telafisi
      PatiIz.IntegrationTests/   # Gerçek PostGIS + MinIO + Keycloak ile uçtan uca API testleri
  frontend/
    Dockerfile
    src/
      app/                       # Rotalar + /api/[...path] aynı-origin proxy'si
      components/                # UI parçaları, harita, fotoğraf girişi
      features/                  # auth, account, cases, sightings, matching
      lib/                       # API istemcisi (CSRF), giriş adresleri, tipler, biçimlendirme
  admin-portal/                  # Moderatör portalı (Next.js, :3001): bildirim kuyruğu, ilan arama, kaldırma/geri alma
    Dockerfile
    src/app/api/admin/[...path]/ # Yalnız /api/admin/* uçlarını API'ye ileten proxy
  docs/
    deploy-karari.md             # VPS + Caddy / yönetilen platform karar ölçütleri
  devops/
    compose.yaml
    .env.example
    keycloak/pati-iz-realm.json  # Realm tanımı (Compose ve testler aynı dosyayı kullanır)
    keycloak/configure.sh        # Ortama bağlı Keycloak ayarları: eski Google IdP'yi siler, moderator rolü, portal istemcisi, geliştirme moderatörü (kcadm)
    postgres/init-keycloak.sh    # Keycloak veritabanı ve kullanıcısı
    minio/init.sh                # Tekrarlanabilir bucket ve uygulama kullanıcısı kurulumu
    scripts/smoke-test.sh        # Çalışan ortama karşı uçtan uca duman testi
```

Frontend, backend koduna referans vermez; yalnız HTTP API'yi kullanır (`src/lib/types.ts` sözleşmeleri elle tutar).

## Hızlı başlangıç (Docker Compose)

Gereksinim: Docker ve Docker Compose v2+.

```bash
cd devops
cp .env.example .env          # yalnız yerel geliştirme değerleri
docker compose up --build
```

| Adres | Ne |
| --- | --- |
| http://localhost:3000 | Uygulama (tarayıcı yalnız bunu kullanır; `/api/*` aynı origin) |
| http://localhost:3001 | Yönetim portalı (moderatörler; `.env`'deki `MODERATOR_EMAIL` / `MODERATOR_PASSWORD` ile giriş) |
| http://localhost:5080/health/ready | API'ye doğrudan erişim (yalnız geliştirici incelemesi için, `127.0.0.1`'e bağlı) |
| http://localhost:59001 | MinIO konsolu (`MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD`) |
| `localhost:55432` | PostgreSQL (`POSTGRES_USER` / `POSTGRES_PASSWORD`) |
| http://localhost:58025 | Mailpit: gönderilen tüm e-postalar (Keycloak doğrulama/şifre sıfırlama, ihbar bildirimleri) |
| http://localhost:58080 | Keycloak: giriş/kayıt ekranları; yönetim konsolu `/admin` (`KEYCLOAK_ADMIN_USER` / `KEYCLOAK_ADMIN_PASSWORD`) |

Başlatma sırası sağlık kontrolleriyle yönetilir:

1. `postgres` (`pg_isready`) ve `minio` (`mc ready`) hazır olur.
2. `minio-init` çalışır: bucket'ı oluşturur, anonim erişimi kapatır, yalnız bu bucket'a yetkili bir
   uygulama kullanıcısı tanımlar ve çıkar. Bu adım her `up` komutunda tekrar çalışır ve aynı sonucu verir.
3. `postgres-init`, Keycloak'un ayrı veritabanını ve kullanıcısını oluşturur (tekrarlanabilir).
4. `keycloak` realm'i ilk açılışta `pati-iz-realm.json`'dan içe aktarır (var olan realm'e dokunmaz);
   `keycloak-config`, `.env`'de `MODERATOR_EMAIL` tanımlıysa yönetim portalı için geliştirme moderatörünü oluşturur.
5. `api` migration'ları uygular ve `/health/ready` (DB + depo) sağlıklı olunca hazır sayılır.
6. `frontend`, `admin-portal` ve `worker` başlar (worker, API sağlıklı olduktan sonra; `mailpit` de hazır olmalı).

> Faz 3'ten önce kurulmuş bir ortamı güncelliyorsanız `.env`'ye `.env.example`'daki yeni değişkenleri
> (`KEYCLOAK_ADMIN_PORTAL_CLIENT_SECRET`, `ADMIN_PORTAL_BASE_URL`, `ADMIN_PORTAL_PORT`, `MODERATOR_*`) ekleyin.
> Realm yalnız ilk açılışta içe aktarıldığı için rol, portal istemcisi ve moderatör `keycloak-config` tarafından eklenir.

Veriler `pati-iz_postgres-data` ve `pati-iz_minio-data` adlı Docker named volume'larında kalır. Sıfırdan başlamak için:
`docker compose down -v`.

> Compose proje adı `pati-iz` olarak sabitlendi. Klasör adı (`devops`) başka projelerle çakışabileceği için
> kapsayıcı, volume ve ağ adları bu önekle oluşur.

## Compose olmadan geliştirme

Yalnız altyapıyı Compose ile çalıştırıp API ve frontend'i yerelde geliştirme modunda açabilirsiniz:

```bash
# 1) Altyapı
cd devops && cp .env.example .env
docker compose up -d postgres minio minio-init mailpit postgres-init keycloak keycloak-config

# 2) API (http://localhost:5080). appsettings.Development.json yukarıdaki .env değerleriyle eşleşir.
cd backend
dotnet tool restore
dotnet ef database update -p src/PatiIz.Infrastructure -s src/PatiIz.Api
dotnet run --project src/PatiIz.Api --launch-profile http

# 2b) Worker (ayrı terminal): e-postalar Mailpit'e (localhost:51025) gider.
dotnet run --project src/PatiIz.Worker

# 3) Frontend (http://localhost:3000). /api/* istekleri API_INTERNAL_URL'e iletilir (varsayılan http://localhost:5080).
cd frontend
npm install
npm run dev
```

Docker içinde frontend, API'ye servis adıyla erişir (`API_INTERNAL_URL=http://api:8080`). Bu değer build
sırasında değil, çalışma anında okunur.

## Veritabanı migration'ları

- Migration'lar `backend/src/PatiIz.Infrastructure/Persistence/Migrations` altında, geçmiş tablosu `__ef_migrations_history`.
- **Yerelde elle uygulama:** `dotnet ef database update -p src/PatiIz.Infrastructure -s src/PatiIz.Api`
- **Yeni migration:** `dotnet ef migrations add <Ad> -p src/PatiIz.Infrastructure -s src/PatiIz.Api -o Persistence/Migrations`
- **Compose'da:** API açılışta `Database__ApplyMigrationsOnStartup=true` ile `MigrateAsync()` çalıştırır.
  EF Core 9 ve sonrası migration sırasında veritabanı kilidi alır, bu yüzden birden fazla örnek aynı anda başlasa da güvenlidir.
- **Production için öneri:** açılışta migration yerine `dotnet ef migrations bundle` ya da
  `dotnet ef migrations script --idempotent` çıktısını dağıtım adımında çalıştırın ve bayrağı kapalı tutun.

Tekrarlanabilirlik doğrulaması: `DatabaseTests.Migrations_apply_on_empty_database_and_can_run_repeatedly` boş bir
veritabanında migration'ları üç kez çalıştırır. Geçmiş tablosunda yalnız tanımlı migration'lar bulunur;
PostGIS uzantısı ve tetikleyici de yerindedir. Compose'da API yeniden başlatıldığında log'da
`No migrations were applied. The database is already up to date.` görünür.

## Testler ve doğrulama

```bash
cd backend && dotnet build && dotnet test           # entegrasyon testleri için Docker çalışıyor olmalı
cd frontend && npm run lint && npm run typecheck && npm run build
cd admin-portal && npm run lint && npm run typecheck && npm run build
cd devops && docker compose config --quiet
./devops/scripts/smoke-test.sh http://localhost:3000   # Compose ayaktayken (bash + curl; Keycloak formu ve Mailpit kullanılır)
```

Testlerin kapsadıkları:

- **Birim (70):** X = boylam / Y = enlem sırası ve SRID 4326; koordinat aralıkları; vaka durum geçişleri;
  kapalı vakaya ihbar; PublicId biçimi. JPEG, PNG ve WebP kabul edilir; GIF, metin, tür uyuşmazlığı,
  bayt ve piksel sınırı reddedilir. EXIF/GPS silinir ve EXIF yönlendirmesi uygulanır. DB hatasında yüklenen
  nesne silinir; silme de başarısız olursa anahtar loglanır. İstemci bağlantısı koparsa commit iptal edilmez.
  Faz 1: kapalı vaka düzenlenemez; rızasız iletişim bilgisi reddedilir; iletişim/konum silme kuralları;
  bildirim penceresi hesabı. Faz 2: aday skoru (mesafe %60, zaman %40, kayıptan önceki görülme iki kat ceza).
  Faz 3: telefon/e-posta normalizasyonu, rızasız iletişim reddi, semt anahtarı (Türkçe harfler), arşiv/yeniden açma,
  gerekçesiz kaldırma reddi, bildirim notu kuralları.
- **Entegrasyon (60, gerçek PostGIS + MinIO + Keycloak):** Test kullanıcıları Keycloak Admin API ile
  oluşturulur; giriş, gerçek Keycloak formunun doldurulmasıyla uçtan uca yapılır (authorize → form → callback).
  - Kimlik: kod akışı PAR + PKCE (S256) ile yürür; tarayıcı adresinde yalnız `request_uri` vardır. Çerez
    token taşımaz (oturum kaydı DB'de). `returnUrl` site dışına çıkamaz. E-postası doğrulanmamış hesap oturum
    alamaz. Kayıt Keycloak kayıt ekranını açar. Çıkış oturum kaydını siler, Keycloak çıkış adresini döner ve
    eski çerez artık çalışmaz. 5 hatalı şifreden sonra Keycloak hesabı geçici kilitler.
  - Aday sıralaması: mesafe metre cinsindendir (1 km ve 3 km'deki vakalar ±%1), yarıçap dışı, kapalı ve
    farklı türdeki vakalar gelmez; eşit mesafede yakın zamanlı vaka öne geçer; herkese açık yanıtta mesafe
    0,5 km'ye yuvarlanır. 5.000 ilanlık tabloda planlayıcı `ix_search_cases_last_seen_location` GiST indeksini
    kendiliğinden seçer (`EXPLAIN`).
  - İlan listesi: yalnız açık ilanlar, en yeni önce; kartta konum, sahip ve açıklama yok; imleçli sayfalama
    her ilanı bir kez ve sırayla döner; bozuk imleç ve sayfa boyutu 400 alır.
  - Bildirimler: ilk ihbar hemen e-postalanır, 15 dakika içindekiler tek özet olur; bildirim kapatılınca e-posta
    gitmez. SMTP hatasında mesaj geri alınır ve tekrar denenince bir kez gönderilir.
  - Düzenleme: eski `version` ile PATCH 409 döner; fotoğraf değişince eski nesne depodan silinir ve URL'deki `v` değişir.
  - Gizlilik: ihbarcının iletişim bilgisi public uçlarda ve **hiçbir log satırında** (Trace seviyesi dahil)
    geçmez, yalnız sahibe döner. Saklama işi 30. günde iletişimi, 90. günde konum ve fotoğrafları siler.
    Hesap silme vakaları, ihbarları, depodaki nesneleri, tüm cihazlardaki oturumları ve Keycloak kullanıcısını
    siler; son 5 dakikada giriş yapılmadıysa 403 `reauthentication_required` döner. Keycloak'a ulaşılamazsa
    uygulama verisi yine silinir ve Keycloak silmesi outbox'tan yeniden denenir.
  - Sahip kontrolleri: listede gizlenen ilan listede ve aramada görünmez ama sayfası açılır; semt araması
    Türkçe harflere duyarsızdır, `%`/`_` kaçışlanır, uzunluk sınırı 400 döner; görüntülenme sayılır, kaldırılan
    ilan sayılmaz; iletişim yalnız rızayla kaydedilir, ayrı uçtan döner ve kapanıştan 30 gün sonra silinir;
    60. gün hatırlatma e-postası → 90. gün arşiv → "Hâlâ arıyorum" ile yeniden açma.
  - Moderasyon: anonim ve normal kullanıcı oturumu `/api/admin/*`'a giremez; rolsüz hesap portal girişinde
    `?hata=yetki` alır; moderatör girişi PAR ile yürür; bildirim → kaldırma (sahibe e-posta, public 404) → geri
    alma; "uygun" kapatma ve özet sayıları; CSRF olmadan yazma reddedilir.
  - Tam akış: giriş → fotoğraflı vaka → anonim fotoğraflı ihbar → inceleme → "Bulundu" → 409.
  - Erişim: public DTO'da sahip bilgisi ve tam konum yok. Başka bir hesap vakaya, ihbarlara ve ihbar
    fotoğrafına erişemez (404). Anonim kullanıcı ihbar fotoğrafını alamaz (401, yönlendirme yok).
    Public foto ucu yalnız ilan fotoğrafını döner.
  - Doğrulama: geçersiz, büyük ve aşırı büyük fotoğraflar sırasıyla 400 ve 413 alır. CSRF token'ı olmayan
    veya sahte token'lı yazma isteği reddedilir.
  - Eşzamanlılık: 25 ihbar ile kapatma aynı anda gönderilir; her ihbar 201 ya da 409 alır ve kayıt sayısı tutarlıdır.
  - Veritabanı kuralları: tetikleyici, uygulama kodu olmadan da kapalı vakaya eklemeyi reddeder.
    `media_assets` için CHECK, FK ve unique kısıtları çalışır. Migration tekrarlanabilir. Koordinatlar PostGIS'te doğrudur.
  - Dayanıklılık ve sınırlar: depo kapalıyken 503 döner ve vaka oluşmaz. IP başına ve vaka başına
    rate limit çalışır. API yeniden başladıktan sonra oturum geçerli kalır. Sağlık kontrolü DB ve depoyu doğrular.

## CI

`.github/workflows/ci.yml` her push'ta (`master`) ve pull request'te dört iş çalıştırır:

- **backend:** `global.json`'daki SDK ile restore → Release build → birim testleri → entegrasyon testleri.
  Entegrasyon testleri Testcontainers ile GitHub runner'ının Docker'ında gerçek PostGIS, MinIO ve Keycloak
  başlatır; Keycloak, Compose'daki realm dosyasının aynısını içe aktarır.
  Test sonuçları (`.trx`) artifact olarak yüklenir.
- **frontend** ve **admin-portal:** Node 22, `npm ci` → `lint` → `typecheck` (`next typegen && tsc --noEmit`) → `build`.
- **compose:** `docker compose --env-file .env.example config --quiet`.

Workflow'da sır kullanılmaz; testler kendi geçici konteynerlerini ve parolalarını üretir.

## Örnek demo akışı

1. http://localhost:3000 → **Kayıt ol**: Keycloak'un Türkçe kayıt ekranı açılır ve yalnız e-posta ister.
   Keycloak doğrulama e-postası gönderir: http://localhost:58025 (Mailpit) adresindeki bağlantıyı aynı
   tarayıcıda açın, ardından şifrenizi belirleyin (en az 8 karakter, rakam ve küçük harf). Uygulamaya oturum
   açmış olarak dönersiniz.
2. **Kayıp ilanı oluştur:** adı, türü, son görülme zamanını (yerel saat) ve semt/mahalleyi girin, haritaya
   dokunarak son görüldüğü yeri seçin, isterseniz fotoğraf ekleyin → **İlanı yayınla**.
3. Vaka sayfasında **WhatsApp'ta paylaş** ya da **Bağlantıyı kopyala** → `http://localhost:3000/kayip/<publicId>`.
4. Bağlantıyı gizli pencerede veya telefonda açın (hesap yok). Semt adını ve yaklaşık bölge dairesini görürsünüz.
   **Bu dostumuzu gördünüz mü?** formuyla zamanı, haritadan konumu, açıklamayı ve isteğe bağlı fotoğrafı gönderin.
5. Sahip panelinde ihbarı tam konumu ve fotoğrafıyla görün; **İlgili** veya **İlgisiz** olarak işaretleyin.
6. **🎉 Bulundu** ile vakayı kapatın. Public sayfa "Bulundu" durumunu gösterir ve formu kaldırır. Formu
   atlayıp doğrudan API'ye ihbar gönderen istek `409 case_not_open` alır.
7. **Kayıp ilanları** (`/kayiplar`) sayfasında semt adıyla arayın (`kadikoy` → "Kadıköy"). İlan sayfasının altındaki
   **Bu ilanı bildir** ile bir bildirim gönderin; http://localhost:3001 adresinde moderatör hesabıyla girip
   **Bildirimler** kuyruğundan ilanı inceleyin, gerekçe yazarak kaldırın (sahibe e-posta gider) veya **Geri al** deyin.
8. Başka bir ilan açıkken ana sayfadaki **Bir hayvan gördüm** (`/gordum`): haritadan yer, zaman ve tür seçin;
   yakındaki açık ilanlar mesafe ve zaman yakınlığına göre sıralanır.

Aynı akışın otomatik hâli: `devops/scripts/smoke-test.sh` (45 kontrol; Keycloak formları curl ile doldurulur, doğrulama
ve bildirim e-postaları Mailpit API'sinden okunur).

## Mimari kararlar

- **Katmanlar:** İş kuralları Domain'de (`SearchCase.ChangeStatus`, `Sighting.Submit`, `GeoLocation`).
  Kullanım senaryoları Application'da; EF Core'a `IAppDbContext` üzerinden erişilir, generic repository yok.
  Controller'lar yalnız HTTP eşlemesi yapar. Generic repository ve CQRS altyapısı bilinçli olarak eklenmedi.
  İlk sürümde ayrı worker da yoktu; Faz 1'de neden eklendiği [aşağıda](#arka-plan-işleri-outbox-ve-worker).
- **Kimlik doğrulama:** Keycloak + BFF; ayrıntılar [aşağıda](#kimlik-keycloak-ve-bff). Tarayıcıda yalnız
  HttpOnly `patiiz.auth` cookie'si (SameSite=Lax) bulunur. API korumalı uçlarda hiçbir zaman Keycloak'a
  yönlendirmez; 401/403 ProblemDetails döner. Girişi yalnız `/api/auth/login` başlatır.
- **Aynı origin ve CSRF:** Tarayıcı yalnız frontend origin'ini görür; `src/app/api/[...path]/route.ts`
  istekleri API'ye iletir. Yazma isteklerinin tamamında (anonim ihbar dahil) antiforgery token'ı
  `X-XSRF-TOKEN` başlığıyla doğrulanır. Token `GET /api/auth/csrf` ile alınır, `patiiz.af` cookie'sine
  bağlıdır ve giriş/çıkıştan sonra yenilenir.
- **HTTPS ve Secure cookie:** Varsayılan `appsettings.json` production benzeridir: `Auth:SecureCookies=true`,
  `Http:RequireHttps=true` (HSTS + yönlendirme). Yerel HTTP için bunları `.env` içindeki
  `AUTH_SECURE_COOKIES=false` / `HTTP_REQUIRE_HTTPS=false` ya da `appsettings.Development.json` kapatır.
- **Eşzamanlı kapatma ve ihbar:** `sightings` tablosundaki `BEFORE INSERT` tetikleyicisi vaka satırını
  `FOR SHARE` ile kilitler ve durumun `Open` olduğunu kontrol eder; değilse `SQLSTATE PI409` döner ve API bunu
  409'a çevirir. Kapatma (`UPDATE`) ya ihbardan önce commit olur ve ihbar reddedilir, ya da ihbarın commit
  olmasını bekler. Vaka güncellemelerinde ayrıca `xmin` ile iyimser eşzamanlılık kontrolü yapılır.
- **Vaka düzenleme:** `PATCH /api/cases/{id}` ad, açıklama, son görülme zamanı, semt ve konumu günceller.
  İstek, istemcinin gördüğü `version` değerini (PostgreSQL `xmin`) taşır. Önce bu değer karşılaştırılır,
  ardından UPDATE `WHERE xmin = …` ile çalışır; iki sekmede aynı anda yapılan düzenlemelerden ikincisi
  `409 concurrency_conflict` alır ve arayüz en güncel hâli yükler. Kapalı vaka düzenlenemez (409).
- **Fotoğraf değiştirme:** `PUT /api/cases/{id}/photo` sırası **depoya yeni nesneyi yaz → DB commit → eski
  nesneyi sil** şeklindedir. Eski nesnenin silinmesi aynı transaction'da outbox'a `media.delete` mesajı olarak
  yazılır; böylece commit başarısızsa eski fotoğraf yerinde kalır, commit başarılıysa silme worker tarafından
  (gerekirse yeniden denenerek) mutlaka yapılır. Fotoğraf URL'si `?v={photoId}` taşır; 5 dakikalık public
  önbellek yeni fotoğrafı geciktirmez.
- **Konum:** NetTopologySuite ve `geography(point, 4326)` kullanılır; X = boylam, Y = enlem. Tek giriş noktası
  `GeoLocation.Create(latitude, longitude)`. Public DTO konumu 2 ondalığa (yaklaşık 1 km ızgara) yuvarlar ve
  750 m'lik bir daire gösterir. Tam konum ve ihbar konumları yalnız sahibe döner. Mesafe sorguları için
  bkz. [Aday vaka sıralaması](#aday-vaka-sıralaması-postgis).
- **Rate limiting:** Anonim ihbar için IP başına 10 dakikada 5 istek. Bundan bağımsız olarak vaka başına
  10 dakikada 60 ihbar tavanı var; IP sahteciliğine karşı ikinci savunma hattıdır. "Bir hayvan gördüm"
  araması IP başına dakikada 30 istek. Fotoğraf ihbarın parçası olduğu için ayrı bir kotası yoktur.
  Şifre denemeleri artık bu API'ye gelmez: auth uçlarındaki IP limiti kaldırıldı, yerine Keycloak'un hesap
  bazlı kaba kuvvet koruması geçti. IP limitlerinin doğruluğu dağıtım biçimine bağlıdır
  ([Bilinen sınırlar](#bilinen-sınırlar), [deploy kararı](docs/deploy-karari.md)).
- **İstek boyutu:** JSON gövdeleri için 64 KB; fotoğraflı uçlarda 6 MB (5 MB fotoğraf + alanlar).
  Content-Length sınırı aşıyorsa gövde okunmadan 413 döner.
- **Hata yanıtları:** Tüm hatalar `application/problem+json` biçimindedir ve makinece okunabilir bir `code`
  alanı taşır: `case_not_open`, `invalid_image`, `csrf_failed`, `rate_limited`, `storage_unavailable` (503),
  `database_unavailable` (503), `payload_too_large`, `not_found`. Frontend proxy'si API'ye ulaşamazsa
  `api_unreachable` (503) döner.
- **Zaman:** Tüm zamanlar UTC (`timestamptz`) saklanır. İstemci `datetime-local` değerini UTC ISO'ya çevirir;
  ekranda tarayıcının saat dilimiyle gösterilir.

## Arka plan işleri: outbox ve worker

**Karar neden değişti?** İlk sürümde arka planda yapılacak iş yoktu; her işlem tek bir HTTP isteğinde
başlayıp bitiyordu ve ayrı bir süreç yalnız işletme yükü getirirdi. Faz 1 ile bu durum değişti:

- İhbar bildirimi (ve Faz 2'den beri Keycloak hesap silmesi), dış bir sisteme yapılan ve başarısız olabilen çağrılardır.
  İstek içinde göndermek ya ihbar kaydını SMTP'ye bağımlı kılar ya da commit sonrası çökmede e-postayı kaybettirir.
- 15 dakikalık özet e-postası, hiçbir isteğe bağlı olmayan zamanlanmış bir iştir.
- Saklama süreleri (30/90 gün) periyodik bir temizlik gerektirir.

Bu yüzden **transactional outbox** + ayrı `PatiIz.Worker` süreci eklendi:

- İhbar kaydı ile `outbox_messages` satırı **aynı `SaveChanges` / transaction** içinde yazılır. İkisi birlikte
  commit olur ya da hiçbiri olmaz. Mesaj gövdesi yalnız kimlik içerir (`sightingId`, `caseId`); iletişim
  bilgisi, token veya konum outbox'a yazılmaz.
- Worker mesajı `SELECT … FOR UPDATE SKIP LOCKED LIMIT 1` ile alır, işler ve `processed_at_utc` alanını aynı
  transaction'da doldurur. Birden fazla worker örneği aynı mesajı almadan paralel çalışabilir.
- Hata olursa transaction geri alınır; deneme sayısı ve hata ayrı bir transaction'da kaydedilir, mesaj üstel
  geri çekilmeyle (10 sn × 2ⁿ, en fazla 1 saat) yeniden denenir. 10 denemeden sonra `failed_at_utc` ile ayrılır.
- Teslim garantisi **en az bir kez**dir. İşleyiciler bunu tolere edecek şekilde yazıldı (bildirim durumu
  satırı e-postadan önce güncellenir; depo silmesi idempotent).
- Mesaj türleri: `sighting.submitted`, `sighting.digest`, `media.delete`, `account.identity-delete`.
  (Faz 1'deki `account.confirm` / `account.exists` e-postaları Keycloak'a devredildi.)
- Worker ayrıca `Retention:IntervalMinutes` (varsayılan 60) aralıkla veri yaşam döngüsü işini çalıştırır ve
  14 günden eski işlenmiş outbox satırlarını temizler.
- Migration'ları yalnız API uygular; worker Compose'da API sağlıklı olduktan sonra başlar. Sağlık kontrolü,
  outbox döngüsünün her turda yenilediği kalp atışı dosyasına bakar.

## E-posta ve ihbar bildirimleri

- Application katmanında `IEmailSender` soyutlaması, Infrastructure'da MailKit ile **SMTP adaptörü** var.
  Yerelde Compose `mailpit` servisini kullanır (arayüz: http://localhost:58025).
- **Production sağlayıcısı yalnız yapılandırmayla seçilir**, kod değişmez. Worker ortam değişkenleri:

  | Sağlayıcı | `SMTP_HOST` | `SMTP_PORT` | `SMTP_SECURITY` | `SMTP_USERNAME` |
  | --- | --- | --- | --- | --- |
  | Mailpit (yerel) | `mailpit` | `1025` | `None` | — |
  | Resend | `smtp.resend.com` | `587` | `StartTls` | `resend` |
  | Postmark | `smtp.postmarkapp.com` | `587` | `StartTls` | Server API token |
  | Amazon SES | `email-smtp.<bölge>.amazonaws.com` | `587` | `StartTls` | SMTP kullanıcı adı |

  `SMTP_PASSWORD` ve `EMAIL_FROM_ADDRESS` de `.env`'den gelir; gerçek değerler Git'e girmez.
- **Bildirim kuralı:** Bir vakaya gelen ilk ihbar hemen e-postalanır. Son e-postadan sonraki 15 dakika
  (`Notifications:DigestWindowMinutes`) içinde gelen ihbarlar biriktirilir ve pencere sonunda **tek özet
  e-posta** gider. Durum `case_notification_states` tablosunda (`xmin` ile korunur) tutulur.
- E-postada hayvanın adı, ihbar sayısı, görülme zamanları ve panel bağlantısı bulunur. Konum, not, fotoğraf
  ve ihbarcının iletişim bilgisi e-postaya **konmaz**; ayrıntılar yalnız oturum açmış sahibe gösterilir.
- Sahip, vaka sayfasındaki **İhbar bildirimleri** anahtarıyla (`PATCH /api/cases/{id}/notifications`)
  bildirimleri vaka bazında kapatıp açabilir.
- **Hesap e-postaları** (doğrulama, şifre sıfırlama) Faz 2'den beri Keycloak'un kendi SMTP ayarıyla gider;
  yerelde o da Mailpit'e düşer. Keycloak SMTP ayarları `.env`'deki `KEYCLOAK_SMTP_*` değerlerinden gelir.

## Kimlik: Keycloak ve BFF

**Neden?** Faz 1'de kayıt, doğrulama, şifre ve oturum kodu uygulamanın içindeydi. Şifre sıfırlama, sosyal
giriş ve kaba kuvvet koruması da eklenecekti; bunlar güvenlik açısından hassas ve her uygulamada aynıdır.
Faz 2'de bu sorumluluk Keycloak'a devredildi. Uygulama artık şifre görmez ve saklamaz.

**Akış (Backend-for-Frontend):**

```
Tarayıcı ──/api/auth/login──▶ Next.js proxy ──▶ API ──(PAR, istemci sırrıyla)──▶ Keycloak
   ◀─────────── 302: Keycloak giriş ekranı (adreste yalnız client_id + request_uri) ───────────┘
Tarayıcı ──form──▶ Keycloak ──302 /api/auth/signin-oidc?code=…──▶ API ──(kod + PKCE doğrulayıcı)──▶ Keycloak
   ◀── Set-Cookie: patiiz.auth (yalnız oturum anahtarı) ──┘
```

- API, Keycloak'ta **gizli (confidential) istemcidir** (`pati-iz-bff`): authorization code + PKCE (S256) +
  **PAR** (RFC 9126). Yetkilendirme parametreleri tarayıcı adresinde değil, istemci kimliğiyle doğrulanmış
  backchannel isteğinde gider.
- Token'lar (id/access/refresh) **tarayıcıya hiç gitmez.** Kimlik bilgisi Data Protection ile şifrelenip
  `auth_sessions` tablosunda tutulur; cookie yalnız rastgele oturum anahtarını taşır. Çıkış ya da hesap
  silme oturum satırını sildiği için çalınmış eski bir cookie de işe yaramaz.
- Uygulama kimliği yalnız şu claim'lerden kurar: `sub` (sahiplik anahtarı, `search_cases.owner_sub`),
  `email`, `email_verified`, `auth_time`. **E-postası doğrulanmamış** hesap oturum alamaz.
- Girişte `owner_profiles` (sub, e-posta, doğrulandı mı, son giriş) güncellenir; bildirim e-postaları buradan okunur.
- Frontend proxy'si ve CSRF modeli değişmedi: proxy 302'leri ve birden fazla `Set-Cookie`'yi olduğu gibi
  taşır, yazma istekleri yine `X-XSRF-TOKEN` ister. Giriş/kayıt/yeniden doğrulama tam sayfa gezinmedir.
- `returnUrl` yalnız site içi bir yol olabilir (`//`, `/\` ve mutlak adresler reddedilir).
- Keycloak tarayıcıya `http://localhost:58080` olarak görünür; API ve worker ona Docker ağı üzerinden
  (`keycloak:8080`) gider. `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true` sayesinde token'lardaki `iss` her iki yoldan da aynıdır.
- **Çıkış:** `POST /api/auth/logout` uygulama oturumunu kapatır ve Keycloak'un `end_session` adresini
  (`id_token_hint` + dönüş adresi) döner; frontend oraya gider, böylece Keycloak oturumu da kapanır.

**Keycloak'un sağladıkları (realm: `devops/keycloak/pati-iz-realm.json`):**

- E-posta doğrulaması zorunlu (`verifyEmail`). Keycloak 26.8 bu durumda şifreyi kayıt formunda değil, e-posta
  doğrulandıktan **sonra** sorar; başkasının adresiyle açılmış bir hesap böylece kullanılamaz.
  "Şifremi unuttum" (`resetPasswordAllowed`), e-posta = kullanıcı adı,
  Türkçe arayüz varsayılan. Kullanıcı profilinde yalnız e-posta vardır (ad/soyad istenmez; veri minimizasyonu).
- Şifre kuralı: en az 8, en fazla 128 karakter, en az bir rakam ve bir küçük harf, e-postayla aynı olamaz.
- **Kaba kuvvet koruması:** 5 hatalı denemeden sonra hesap 1 dakikadan başlayıp en fazla 15 dakikaya kadar
  artan sürelerle geçici kilitlenir. Koruma hesap bazlıdır ve veritabanında tutulur (IP'ye ve örnek sayısına bağlı değildir).
- **Sosyal giriş yok:** yalnız e-posta + şifre. Google ile giriş Faz 3'te bilinçli olarak kaldırıldı;
  `keycloak-config` önceki kurulumlardan kalan Google kimlik sağlayıcısını siler.
- Realm dosyası yalnız **ilk** açılışta içe aktarılır; sonraki değişiklikler yönetim konsolundan ya da
  `kcadm` ile yapılır. Sırlar dosyada değil, `${PATIIZ_BFF_CLIENT_SECRET}` gibi ortam değişkenlerindedir.

**Hesap silme için en az yetki:** API ve worker, Keycloak Admin API'ye ayrı bir servis hesabıyla
(`pati-iz-account-admin`, client credentials) bağlanır. Bu istemcinin yalnız `realm-management` →
`manage-users` / `view-users` rolleri vardır; realm ya da istemci ayarlarını okuyamaz/değiştiremez.

**ASP.NET Identity'den geçiş:** `Phase2KeycloakIdentity` migration'ı `search_cases.owner_id` (Guid, FK)
değerini `owner_sub` (metin) sütununa kopyalar, `users` tablosundaki e-postaları `owner_profiles`'a taşır
ve Identity tablolarını kaldırır. Var olan kullanıcıları taşımak için:

1. Migration'dan **önce** `users` tablosunu dışa aktarın (id, e-posta, doğrulandı mı).
2. Her kullanıcıyı Keycloak'a **aynı `id` ile** içe aktarın (realm JSON'undaki `users[].id` ya da Admin
   API). Böylece Keycloak'un `sub` değeri eski kullanıcı kimliğine eşit olur ve ilanların sahipliği korunur.
3. Identity'nin şifre özetleri Keycloak'un biçimiyle uyumlu değildir. Kullanıcıları `requiredActions:
   ["UPDATE_PASSWORD"]` ile içe aktarın ya da "Şifremi unuttum" e-postası gönderin.
4. `Down` migration'ı bilinçli olarak desteklenmez (geri dönüş yedekten yapılır).

## Aday vaka sıralaması (PostGIS)

"Bir hayvan gördüm" (`/gordum`, `GET /api/public/candidate-cases`) hesap gerektirmez. Gördüğünüz yer,
zaman ve isteğe bağlı tür verildiğinde yakındaki **açık** kayıp ilanlarını döner.

1. **Veritabanı** (`CandidateCaseService.Query`): `ST_DWithin(last_seen_location, nokta, yarıçap)` ile aday
   kümesi daraltılır. `geography` türünde çalıştığı için mesafe **metre**dir ve küre yüzeyinde (sferoit)
   hesaplanır. Bu koşul GiST indeksini (`ix_search_cases_last_seen_location`) kullanır; `ST_Distance(…) < r`
   yazılsaydı indeks kullanılamazdı. Zaman penceresi: kaybolma zamanı görülmeden en fazla 90 gün önce,
   en fazla 6 saat sonra. Sonuç `ST_Distance` ile sıralanır, en fazla 50 aday döner.
2. **Uygulama** (`ScoreOf`): `skor = 100 × (1 − (0,6 × mesafe/yarıçap + 0,4 × |saat farkı|/72))`, cezalar
   1'de kırpılır. Kaybolmadan **önce** görülme (tolerans içinde) iki kat cezalandırılır. Sıralama skor, sonra mesafe.
3. **Gizlilik:** Yanıt ilanın tam konumunu ve gerçek mesafeyi içermez; mesafe 0,5 km'ye yuvarlanır (en az
   0,5 km). Farklı noktalardan yapılan aramalarla son görülme yerinin üçgenlenmesi böylece zorlaşır ve IP
   başına dakikada 30 arama sınırı vardır. Aramadaki konum saklanmaz; varsayılan log seviyesinde
   (`Microsoft.AspNetCore: Warning`) istek adresleri, dolayısıyla sorgudaki koordinatlar da loglanmaz.

Varsayılan yarıçap 5 km, en fazla 20 km. Testler gerçek mesafenin metre cinsinden döndüğünü (±%1) ve
`EXPLAIN` planında GiST indeksinin kullanıldığını doğrular. Test, aynı transaction'da Türkiye geneline yayılmış
5.000 açık ilan ekleyip `ANALYZE` çalıştırır ve planlayıcı ayarlarına dokunmaz; transaction geri alınır.

**Herkese açık ilan listesi** (`/kayiplar`, `GET /api/public/cases`): paylaşılan açık ilanlar kartlar hâlinde
(fotoğraf, ad, tür, sahibin yazdığı semt/mahalle, son görülme zamanı). Kartta harita konumu yoktur; yaklaşık
bölge yalnızca ilan sayfasında görünür. Bulunan/kapatılan ilanlar listeden düşer. Sayfalama imleçlidir
(`created_at_utc`, `public_id`), kısmi indeks `ix_search_cases_open_listing` yalnız açık ilanları kapsar.

## İlan sahibinin kontrolleri ve yaşam döngüsü

- **Listede gösterme:** İlan açılırken ya da vaka sayfasındaki **Görünürlük ve iletişim** kartından
  "Kayıp ilanları listesinde göster" kapatılabilir. Kapalı ilan `/kayiplar` listesinde ve semt aramasında
  görünmez; bağlantıyla açılmaya ve **Bir hayvan gördüm** eşleşmesinde önerilmeye devam eder.
- **Semt araması:** `/kayiplar` sayfasındaki arama kutusu (`GET /api/public/cases?area=…`). Arama Türkçe harflere duyarsızdır
  (`kadikoy` = "Kadıköy", `İSTİNYE` = "istinye"): yazılan semt adının sadeleştirilmiş hâli
  `area_search_key` kolonunda tutulur ve `pg_trgm` GIN kısmi indeksiyle (`ix_search_cases_area_search`)
  `LIKE '%…%'` olarak aranır; `%` ve `_` kaçışlanır. 2–60 karakter kabul edilir.
- **Görüntülenme:** İlan sayfası açıldığında `POST …/views` çağrılır; sayaç `case_view_counters` tablosunda
  tek SQL upsert ile artar (vaka satırına ve onun `xmin` sürüm kolonuna dokunmaz, düzenleme çakışması doğurmaz).
  Sayı kartta, ilan sayfasında ve sahip panelinde herkese açık gösterilir.
- **Eski ilanlar:** Açık ilan **60 gün** boyunca güncellenmezse sahibine "hâlâ arıyor musunuz?" e-postası gider;
  **90. günde** ilan **arşive** alınır (silinmez, listeden düşer, ihbar kabul etmez) ve sahibine haber verilir.
  Sahip **Hâlâ arıyorum** ya da **İlanı yeniden aç** ile süreyi sıfırlar. Süreler `StaleCases:*` ayarlarıyla
  değişir; iş worker'da saklama işiyle aynı turda, toplu ve tekrar çalıştırılabilir şekilde yürür.

## Moderasyon ve yönetim portalı

- **Bildirim:** Herkes (hesapsız) ilan sayfasındaki **Bu ilanı bildir** ile neden (sahte/dolandırıcılık,
  uygunsuz içerik, mükerrer, hayvan bulunmuş, diğer) ve isteğe bağlı not gönderir. Bildirenin kimliği ve IP'si saklanmaz.
- **Portal** (`admin-portal/`, http://localhost:3001) ayrı bir Next.js uygulamasıdır ve yalnız `/api/admin/*`
  uçlarını kullanır: özet sayılar, bildirim kuyruğu ("Uygun, kapat"), ilan arama (ad, semt, ilan kodu, durum),
  ilan inceleme, **gerekçeli kaldırma** ve **geri alma**. Kaldırılan ilan silinmez; herkese açık sayfası ve
  fotoğrafı 404 döner, bekleyen bildirimleri kapanır ve sahibine gerekçeyle e-posta gider.
- **Kimlik:** Portal için ayrı Keycloak istemcisi (`pati-iz-admin-portal`, PAR + PKCE zorunlu) ve ayrı çerez
  (`patiiz.admin`, `SameSite=Strict`, 8 saat) kullanılır. Kullanıcının site oturumu portala geçmez. Giriş,
  ID token'daki realm rolleri arasında `moderator` yoksa reddedilir (`/?hata=yetki`). Her moderatör işlemi
  kim/ne/neden olarak loglanır.
- **Moderatör ekleme:** Keycloak yönetim konsolunda kullanıcıya `moderator` realm rolünü verin. Geliştirmede
  `keycloak-config`, `.env`'deki `MODERATOR_EMAIL` / `MODERATOR_PASSWORD` ile bir moderatör oluşturur.

## Erişilebilirlik

Faz 3'te ana site, sahip paneli ve yönetim portalı **axe-core 4.14** ile WCAG 2.2 A/AA + best-practice
kurallarına karşı tarandı ve klavyeyle elle denendi. Bulunan ve düzeltilen sorunlar:

- **Renk kontrastı:** turuncu birincil düğmeler (beyaz yazı / amber-600, 3,2:1) amber-700'e; yardımcı metinler
  stone-500'den stone-600'e; WhatsApp düğmesi (beyaz / #25D366, 2:1) koyu yazıya çekildi. Form alanı
  kenarlıkları 3:1'i (WCAG 1.4.11) karşılayacak şekilde koyulaştırıldı.
- **Form hataları:** hata ve ipucu metinleri alana `aria-describedby` ile bağlanır, hatalı alan
  `aria-invalid` alır; gönderimde odak ilk hatalı alana taşınır. Yeni ilan formu zorunlu alanları istemcide de denetler.
- **Gezinme:** "İçeriğe geç" bağlantısı, görünür odak çerçeveleri, 44 px dokunma hedefleri; 320 px genişlikte
  yatay kaydırma yok (ilan kartları tek sütuna düşer).
- **Durum duyuruları:** liste sonuç sayısı, bildirim ve iletişim sonuçları `role="status"` / `alert` ile okunur.

Son taramada tüm sayfalarda axe ihlali yoktur. Harita (Leaflet) için klavye alternatifi **Konumumu kullan**
düğmesidir; ekran okuyucuyla haritadan nokta seçmek hâlâ zordur (bilinen sınır).

## Gizlilik, saklama süreleri ve KVKK

- **İhbarcı iletişim bilgisi:** İhbar formunda isteğe bağlı telefon/e-posta alanı vardır. Doldurulursa açık
  rıza kutusu zorunludur (alan Domain'de ve DB'de `CHECK` ile rızaya bağlıdır; rıza zamanı saklanır).
  Bilgi yalnız sahibe dönen DTO'da yer alır; public uçlarda, e-postalarda, outbox'ta ve loglarda bulunmaz.
  Entegrasyon testi public yanıtları ve Trace seviyesindeki tüm log satırlarını bu değer için tarar.
- **İlan sahibinin iletişim bilgisi:** İlan açılırken ya da sonradan isteğe bağlı telefon (E.164'e
  normalize edilir) ve e-posta girilebilir; KVKK açık rıza kutusu zorunludur (DB `CHECK`). Bilgi ilan
  sayfasına gömülmez: ziyaretçi **İletişim bilgisini göster** dediğinde ayrı, rate-limit'li ve `no-store`
  bir uçtan gelir; böylece arama motorları ve toplu kazıma kolayca toplayamaz. Sahip bilgiyi her an siler.
- **Veri yaşam döngüsü (worker'da zamanlanmış iş):**
  - Vaka kapandıktan, arşive alındıktan veya kaldırıldıktan **30 gün** sonra ihbarcıların ve ilan sahibinin
    paylaştığı iletişim bilgisi silinir.
  - **90 gün** sonra ihbar fotoğrafları (DB satırı + depo nesnesi, outbox ile) ve ihbar konumları silinir;
    `location_erased_at_utc` doldurulur ve panel "konum silindi" gösterir.
  - İş toplu (batch) ve tekrar çalıştırılabilir; süreler `Retention:*` ayarlarıyla değiştirilebilir.
- **Aydınlatma metni:** `/aydinlatma` sayfası (KVKK m.10 yapısında; veri sorumlusu bilgileri yayından önce doldurulmalı).
  Sayfa altından, ihbar formundan ve Hesabım sayfasından bağlantı verilir. Keycloak kayıt ekranı için realm
  ayarlarında kullanım koşulları (Terms and Conditions) adımı açılabilir; bugün kapalıdır.
- **Hesabımı sil:** `/panel/hesap` → onay kutusu → `POST /api/auth/account/delete`.
  - Şifre bu uygulamada olmadığı için **yakın zamanda giriş** şartı aranır: `auth_time` son 5 dakika içinde
    değilse `403 reauthentication_required` döner ve arayüz kullanıcıyı Keycloak'ta şifresini yeniden
    girmeye gönderir (`prompt=login`, `max_age=0`).
  - Tek transaction'da vakalar, ihbarlar, bildirim durumları, medya satırları, `owner_profiles` ve **tüm
    cihazlardaki** `auth_sessions` satırları silinir; depo nesneleri için `media.delete`, Keycloak kullanıcısı
    için `account.identity-delete` outbox mesajları aynı transaction'da yazılır.
  - Commit'ten hemen sonra API Keycloak kullanıcısını Admin API ile siler ve mesajı işlenmiş sayar. Keycloak'a
    ulaşılamazsa kullanıcıya yine başarı döner (uygulama verisi silinmiştir); silme worker tarafından üstel
    geri çekilmeyle yeniden denenir. Keycloak'ta kullanıcı zaten yoksa (404) silme başarılı sayılır.
  - Adaptör `IIdentityProviderAccountDeleter` arkasındadır (`KeycloakAccountDeleter`); Faz 1'deki silme
    akışı değişmeden sağlayıcı değiştirildi.

## Fotoğraf depolama ve erişim kararı

- **Yükleme yolu:** Fotoğraf, ilgili kaydı oluşturan istekle aynı `multipart/form-data` gövdesinde gelir
  (`POST /api/cases`, `POST /api/public/cases/{publicId}/sightings`). Ayrı bir yükleme ucu olmadığı için
  ihbar fotoğrafı ihbarla aynı rate limit ve boyut sınırına tabidir.
- **Doğrulama sırası:** bayt sınırı (5 MB) → gerçek biçim (dosya imzası; JPEG/PNG/WebP) → bildirilen
  Content-Type ile uyum → piksel sınırı (40 MP, kenar ≤ 10.000; kod çözmeden önce) → kod çözme.
  Ardından görsel EXIF yönüne göre döndürülür, uzun kenarı 1600 px'e indirilir ve **WebP olarak yeniden
  kodlanır**. Bu işlem EXIF/GPS dahil tüm metadata'yı atar.
- **Anahtarlar:** Backend üretir: `cases/{caseId}/{mediaId}.webp`, `sightings/{sightingId}/{mediaId}.webp`.
  Kullanıcının dosya adı hiçbir yerde kullanılmaz. PostgreSQL'de anahtar ve metadata tutulur
  (`media_assets`: tür, boyut, genişlik, yükseklik).
- **Bağlılık kuralı (DB'de):** `case_id` ve `sighting_id` gerçek FK'lerdir. `CHECK num_nonnulls(case_id, sighting_id) = 1`
  kuralı bir dosyanın tam olarak bir kayda bağlı olmasını sağlar. Kısmi unique index'ler vaka başına bir
  ilan fotoğrafını ve ihbar başına en fazla bir fotoğrafı garanti eder.
- **Depo:** Özel MinIO bucket'ı kullanılır (anonim erişim kapalı). API, root yerine yalnız bu bucket'ta
  Get/Put/Delete yetkisi olan bir kullanıcıyla bağlanır. Kimlik bilgileri yalnız API ortamında bulunur.
- **Sunum:** İstemci hiçbir zaman MinIO adresini, presigned URL'yi ya da StorageKey'i görmez; baytlar API
  üzerinden akıtılır.
  - `GET /api/public/cases/{publicId}/photo`: Herkese açıktır. Sorgu `media_assets.case_id` üzerinden
    kurulduğu için **yalnız ilan fotoğrafını** döner, ihbar fotoğrafına ulaşmanın bir yolu yoktur.
    `Cache-Control: public, max-age=300`.
  - `GET /api/cases/{id}/sightings/{sightingId}/photo`: Oturum ister ve sorgunun içinde vaka sahipliğini
    doğrular (başkası için 404). `Cache-Control: private, no-store`. Moderatörler ihbar fotoğraflarını görmez; yalnız ilan fotoğrafını
    `/api/admin/cases/{id}/photo` üzerinden (kaldırılmış ilan dahil) görür.
- **Tutarlılık:** Sıra şöyledir: depoya yaz → DB'ye commit et. DB adımı başarısız olursa nesne silinmeye
  çalışılır; silme de başarısız olursa `StorageKey` yapılandırılmış log olarak (EventId 4101) kaydedilir.
  DB commit'i istemcinin iptal token'ını kullanmaz, böylece commit sonrası bağlantı kopsa da görsel silinmez.
  Depo erişilemezse 503 `storage_unavailable` döner ve kayıt oluşmaz.

## API uçları

| Yöntem | Yol | Erişim |
| --- | --- | --- |
| GET | `/api/auth/csrf` | Herkes: antiforgery token'ı |
| GET | `/api/auth/login?returnUrl=&reauth=` | Herkes: Keycloak girişine 302 (PAR + PKCE) |
| GET | `/api/auth/register?returnUrl=` | Herkes: Keycloak kayıt ekranına 302 |
| GET | `/api/auth/signin-oidc` | Keycloak dönüşü (OIDC callback) |
| POST | `/api/auth/logout` | Oturum: `{ logoutUrl }` (Keycloak oturumunu kapatma adresi) |
| POST | `/api/auth/account/delete` (son 5 dakikada giriş ister) | Oturum |
| GET | `/api/auth/me` (`{ id: sub, email }`) | Oturum |
| POST | `/api/cases` (multipart) | Oturum |
| GET | `/api/cases/mine`, `/api/cases/{id}`, `/api/cases/{id}/sightings` | Sahip |
| PATCH | `/api/cases/{id}` (metin + konum, `version` zorunlu) | Sahip |
| PUT | `/api/cases/{id}/photo` (multipart) | Sahip |
| PATCH | `/api/cases/{id}/notifications` (`{ "enabled": bool }`) | Sahip |
| PATCH | `/api/cases/{id}/status` (`Found` / `Closed`; açık veya arşivdeki ilan) | Sahip |
| PATCH | `/api/cases/{id}/listing` (`{ "listedPublicly": bool }`) | Sahip |
| PUT | `/api/cases/{id}/contact` (`{ phone?, email?, consent }`; boş gönderim siler) | Sahip |
| POST | `/api/cases/{id}/confirm` ("Hâlâ arıyorum" / arşivdeki ilanı yeniden aç) | Sahip |
| PATCH | `/api/cases/{id}/sightings/{sightingId}/status` (`Relevant` / `Dismissed` / `Pending`) | Sahip |
| GET | `/api/cases/{id}/sightings/{sightingId}/photo` | Sahip |
| GET | `/api/public/cases?species&area&cursor&pageSize` (açık ve listede gösterilen ilan kartları, konumsuz) | Herkes (IP başına dakikada 30) |
| GET | `/api/public/cases/{publicId}` (kaldırılan ilan 404) | Herkes |
| GET | `/api/public/cases/{publicId}/contact` (sahibin rızayla paylaştığı telefon/e-posta, `no-store`) | Herkes (IP başına saatte 20) |
| POST | `/api/public/cases/{publicId}/views` (görüntülenme sayacı, 204) | Herkes (CSRF + IP başına dakikada 30) |
| POST | `/api/public/cases/{publicId}/reports` (`{ reason, note? }`, 202) | Herkes (CSRF + IP başına saatte 10) |
| GET | `/api/public/cases/{publicId}/photo` | Herkes (yalnız ilan fotoğrafı) |
| POST | `/api/public/cases/{publicId}/sightings` (multipart) | Herkes (CSRF + rate limit + 6 MB) |
| GET | `/api/public/candidate-cases?latitude&longitude&seenAt&species&radiusKm` | Herkes (IP başına dakikada 30) |
| GET | `/api/admin/auth/login?returnUrl=`, `/api/admin/auth/signin-oidc` | Portal girişi (ayrı Keycloak istemcisi, PAR + PKCE) |
| GET | `/api/admin/auth/me`, `/api/admin/auth/csrf` · POST `/api/admin/auth/logout` | Moderatör |
| GET | `/api/admin/dashboard`, `/api/admin/reports?pendingOnly`, `/api/admin/cases?q&status&page`, `/api/admin/cases/{id}`, `/api/admin/cases/{id}/photo` | Moderatör |
| POST | `/api/admin/reports/{id}/dismiss`, `/api/admin/cases/{id}/remove` (`{ reason }`), `/api/admin/cases/{id}/restore` | Moderatör (CSRF) |
| GET | `/health/live`, `/health/ready` | Sağlık kontrolleri (yalnız API portunda) |

## Bilinen sınırlar

- **İstemci IP'si:** Next.js, gelen `X-Forwarded-For` başlığına dokunmaz. Frontend doğrudan internete
  açıksa bu değer sahtelenebilir ve IP bazlı limit (ihbar, arama) atlatılabilir; vaka başına tavan yine de
  geçerlidir. Production'da frontend'in önünde bu başlığı gerçek istemci IP'siyle **ezen** bir ters proxy
  olmalı ve TLS orada sonlanmalıdır. API'nin `ReverseProxy:TrustAllProxies` ayarı yalnız API'nin frontend
  dışında erişilemediği ağlarda açılmalıdır. Hangi katmanın başlığı yazacağı dağıtım hedefine bağlıdır:
  Caddy varsayılan olarak ezer, bazı yönetilen platformlar ekler ya da ayrı bir başlık kullanır →
  [docs/deploy-karari.md, ölçüt 3](docs/deploy-karari.md).
- **Rate limit sayaçları** bellek içindedir. Tek API örneğinde (VPS + Caddy) yeterlidir; platform API'yi
  birden fazla örneğe ölçeklerse ya örnek sayısı 1'e sabitlenmeli ya da dağıtık bir limiter (ör. Redis)
  eklenmelidir → [docs/deploy-karari.md, ölçüt 5](docs/deploy-karari.md). Şifre
  denemeleri bu sınırdan etkilenmez: Keycloak'un kaba kuvvet koruması veritabanındadır.
- **Keycloak production ayarları** (HTTPS alan adı, `KC_PROXY_HEADERS`, `start` modu ve optimize imaj)
  dağıtım kararıyla birlikte yapılacak; Compose bugün `start-dev` kullanır.
- **OpenStreetMap karoları** geliştirme ve demo içindir. Yüksek trafikte OSM kullanım politikasına uygun
  bir karo sağlayıcısı seçilmelidir.
- Keycloak ekranları varsayılan temayla Türkçedir; Pati İz'e özel tema henüz yok.
- **Moderatör rolü geri alınınca** portal oturumu en geç 8 saatte (oturum süresi, kayan değil) düşer; rol her
  istekte Keycloak'a sorulmaz. Acil durumda Keycloak'ta kullanıcının oturumları kapatılmalı ve API yeniden başlatılmalıdır.
- **Görüntülenme sayısı** yaklaşıktır: tarayıcı başına 24 saatte bir sayılır (localStorage), IP başına rate limit
  vardır; bot veya gizli pencere ayrımı yapılmaz.
- Outbox'ta `failed_at_utc` dolan (10 denemeyi aşan) mesajlar için arayüz yok; SQL ile incelenip
  `failed_at_utc = NULL, attempts = 0` yapılarak yeniden kuyruğa alınabilir.

## Sonraki sürümler

Faz 1 (bildirim, outbox, KVKK), Faz 2 (Keycloak, aday sıralaması, dağıtım ölçütleri) ve Faz 3 (moderasyon
portalı, sahip iletişimi, görüntülenme, listede gizleme, semt araması, eski ilan arşivi, erişilebilirlik) tamamlandı. Kalan işler:

1. **Dağıtım:** [docs/deploy-karari.md](docs/deploy-karari.md) ölçütleriyle hedefin seçilmesi, production
   Compose profili ve Keycloak'un production modu.
2. **Gözlemlenebilirlik:** OpenTelemetry (iz, metrik), worker sağlık metriği, OpenAPI belgesi.
3. **Keycloak Türkçe teması**, web push bildirimi, frontend testleri.
4. **Fotoğraf benzerliğiyle yeniden sıralama:** İlan ve ihbar fotoğraflarından görsel gömme (embedding)
   çıkarıp (ör. pgvector) aday listesini benzerlik skoruyla yeniden sıralamak.
