# Pati İz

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
- [Örnek demo akışı](#örnek-demo-akışı)
- [Mimari kararlar](#mimari-kararlar)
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
| Kimlik | ASP.NET Core Identity 10.0.16, HttpOnly cookie | Data Protection anahtarları DB'de |
| Nesne depolama | MinIO (S3 uyumlu), AWSSDK.S3 4.1.4.2 | Özel bucket |
| MinIO imajı | `cgr.dev/chainguard/minio` (digest ile sabit) | Resmî `minio/minio` imajları artık Docker Hub ve Quay'de yayınlanmıyor (pull reddediliyor). Chainguard imajı upstream kaynaktan derleniyor ve `mc` istemcisini de içeriyor |
| Görsel işleme | SkiaSharp 4.159.0 (MIT) + `NativeAssets.Linux.NoDependencies` | ImageSharp 3.1.x'te bilinen güvenlik açıkları var; 3.2+ ve 4.x ise derlemede lisans anahtarı istiyor |
| Frontend | Next.js **16.5.1** (App Router, Cache Components açık), React 19.3, TypeScript, Tailwind CSS 4.3 | `output: "standalone"` |
| Harita | Leaflet 1.9.4 + react-leaflet 5.0.0, OpenStreetMap karoları | Atıf haritada ve sayfa altında görünür |
| Testler | xUnit 2.9, WebApplicationFactory, Testcontainers 4.17 | Gerçek PostGIS ve MinIO konteynerleri |

Geliştirme makinesinde doğrulanan araçlar: .NET SDK 10.0.405, Node.js 20.20 (Docker imajında 22),
npm 10.8, Docker 29.6, Compose v5.3.

## Proje yapısı

```
pati-iz/
  backend/
    PatiIz.sln
    Directory.Build.props        # net10.0, nullable, uyarılar hata
    global.json
    .config/dotnet-tools.json    # dotnet-ef 10.0.16 (yerel araç)
    Dockerfile
    src/
      PatiIz.Domain/             # Varlıklar, durumlar, iş kuralları (SearchCase, Sighting, MediaAsset, GeoLocation)
      PatiIz.Application/        # Kullanım senaryoları: CaseService, SightingService, MediaUploadCoordinator
      PatiIz.Infrastructure/     # EF Core + PostGIS, Identity, S3/MinIO adaptörü, SkiaSharp görsel işleyici, migration'lar
      PatiIz.Api/                # Controller'lar, auth/CSRF, ProblemDetails, rate limiting, composition root
    tests/
      PatiIz.UnitTests/          # Domain kuralları, görsel doğrulama/EXIF, yükleme telafisi
      PatiIz.IntegrationTests/   # Gerçek PostGIS + MinIO ile uçtan uca API testleri
  frontend/
    Dockerfile
    src/
      app/                       # Rotalar + /api/[...path] aynı-origin proxy'si
      components/                # UI parçaları, harita, fotoğraf girişi
      features/                  # auth, cases, sightings
      lib/                       # API istemcisi (CSRF), tipler, biçimlendirme
  devops/
    compose.yaml
    .env.example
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
| http://localhost:5080/health/ready | API'ye doğrudan erişim (yalnız geliştirici incelemesi için, `127.0.0.1`'e bağlı) |
| http://localhost:59001 | MinIO konsolu (`MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD`) |
| `localhost:55432` | PostgreSQL (`POSTGRES_USER` / `POSTGRES_PASSWORD`) |

Başlatma sırası sağlık kontrolleriyle yönetilir:

1. `postgres` (`pg_isready`) ve `minio` (`mc ready`) hazır olur.
2. `minio-init` çalışır: bucket'ı oluşturur, anonim erişimi kapatır, yalnız bu bucket'a yetkili bir
   uygulama kullanıcısı tanımlar ve çıkar. Bu adım her `up` komutunda tekrar çalışır ve aynı sonucu verir.
3. `api` migration'ları uygular ve `/health/ready` (DB + depo) sağlıklı olunca hazır sayılır.
4. `frontend` başlar.

Veriler `pati-iz_postgres-data` ve `pati-iz_minio-data` adlı Docker named volume'larında kalır. Sıfırdan başlamak için:
`docker compose down -v`.

> Compose proje adı `pati-iz` olarak sabitlendi. Klasör adı (`devops`) başka projelerle çakışabileceği için
> kapsayıcı, volume ve ağ adları bu önekle oluşur.

## Compose olmadan geliştirme

Yalnız altyapıyı Compose ile çalıştırıp API ve frontend'i yerelde geliştirme modunda açabilirsiniz:

```bash
# 1) Altyapı
cd devops && cp .env.example .env
docker compose up -d postgres minio minio-init

# 2) API (http://localhost:5080). appsettings.Development.json yukarıdaki .env değerleriyle eşleşir.
cd backend
dotnet tool restore
dotnet ef database update -p src/PatiIz.Infrastructure -s src/PatiIz.Api
dotnet run --project src/PatiIz.Api --launch-profile http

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
cd frontend && npm run lint && npm run build
cd devops && docker compose config --quiet
./devops/scripts/smoke-test.sh http://localhost:3000   # Compose ayaktayken (bash + curl)
```

Testlerin kapsadıkları:

- **Birim (30):** X = boylam / Y = enlem sırası ve SRID 4326; koordinat aralıkları; vaka durum geçişleri;
  kapalı vakaya ihbar; PublicId biçimi. JPEG, PNG ve WebP kabul edilir; GIF, metin, tür uyuşmazlığı,
  bayt ve piksel sınırı reddedilir. EXIF/GPS silinir ve EXIF yönlendirmesi uygulanır. DB hatasında yüklenen
  nesne silinir; silme de başarısız olursa anahtar loglanır. İstemci bağlantısı koparsa commit iptal edilmez.
- **Entegrasyon (15, gerçek PostGIS + MinIO):**
  - Tam akış: kayıt → fotoğraflı vaka → anonim fotoğraflı ihbar → inceleme → "Bulundu" → 409.
  - Erişim: public DTO'da sahip bilgisi ve tam konum yok. Başka bir hesap vakaya, ihbarlara ve ihbar
    fotoğrafına erişemez (404). Anonim kullanıcı ihbar fotoğrafını alamaz (401, yönlendirme yok).
    Public foto ucu yalnız ilan fotoğrafını döner.
  - Doğrulama: geçersiz, büyük ve aşırı büyük fotoğraflar sırasıyla 400 ve 413 alır. CSRF token'ı olmayan
    veya sahte token'lı yazma isteği reddedilir.
  - Eşzamanlılık: 25 ihbar ile kapatma aynı anda gönderilir; her ihbar 201 ya da 409 alır ve kayıt sayısı tutarlıdır.
  - Veritabanı kuralları: tetikleyici, uygulama kodu olmadan da kapalı vakaya eklemeyi reddeder.
    `media_assets` için CHECK, FK ve unique kısıtları çalışır. Migration tekrarlanabilir. Koordinatlar PostGIS'te doğrudur.
  - Dayanıklılık ve sınırlar: depo kapalıyken 503 döner ve vaka oluşmaz. IP başına ve vaka başına
    rate limit çalışır. API yeniden başladıktan sonra oturum geçerli kalır.

## Örnek demo akışı

1. http://localhost:3000 → **Kayıt ol** (e-posta + en az 8 karakterli, rakam içeren şifre).
2. **Kayıp ilanı oluştur:** adı, türü, son görülme zamanını (yerel saat) ve semt/mahalleyi girin, haritaya
   dokunarak son görüldüğü yeri seçin, isterseniz fotoğraf ekleyin → **İlanı yayınla**.
3. Vaka sayfasında **WhatsApp'ta paylaş** ya da **Bağlantıyı kopyala** → `http://localhost:3000/kayip/<publicId>`.
4. Bağlantıyı gizli pencerede veya telefonda açın (hesap yok). Semt adını ve yaklaşık bölge dairesini görürsünüz.
   **Bu dostumuzu gördünüz mü?** formuyla zamanı, haritadan konumu, açıklamayı ve isteğe bağlı fotoğrafı gönderin.
5. Sahip panelinde ihbarı tam konumu ve fotoğrafıyla görün; **İlgili** veya **İlgisiz** olarak işaretleyin.
6. **🎉 Bulundu** ile vakayı kapatın. Public sayfa "Bulundu" durumunu gösterir ve formu kaldırır. Formu
   atlayıp doğrudan API'ye ihbar gönderen istek `409 case_not_open` alır.

Aynı akışın otomatik hâli: `devops/scripts/smoke-test.sh` (21 kontrol).

## Mimari kararlar

- **Katmanlar:** İş kuralları Domain'de (`SearchCase.ChangeStatus`, `Sighting.Submit`, `GeoLocation`).
  Kullanım senaryoları Application'da; EF Core'a `IAppDbContext` üzerinden erişilir, generic repository yok.
  Controller'lar yalnız HTTP eşlemesi yapar. Generic repository, CQRS altyapısı ve ayrı worker projesi bilinçli olarak eklenmedi.
- **Kimlik doğrulama:** ASP.NET Core Identity ve HttpOnly `patiiz.auth` cookie'si (SameSite=Lax).
  Data Protection anahtarları PostgreSQL'de (`data_protection_keys`) tutulur, böylece yeniden başlatmada
  oturumlar düşmez. API hiçbir zaman HTML login sayfasına yönlendirmez; 401/403 ProblemDetails döner.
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
- **Konum:** NetTopologySuite ve `geography(point, 4326)` kullanılır; X = boylam, Y = enlem. Tek giriş noktası
  `GeoLocation.Create(latitude, longitude)`. Public DTO konumu 2 ondalığa (yaklaşık 1 km ızgara) yuvarlar ve
  750 m'lik bir daire gösterir. Tam konum ve ihbar konumları yalnız sahibe döner. GiST indeksleri hazır;
  mesafe sorguları henüz yok.
- **Rate limiting:** Anonim ihbar için IP başına 10 dakikada 5 istek. Bundan bağımsız olarak vaka başına
  10 dakikada 60 ihbar tavanı var; IP sahteciliğine karşı ikinci savunma hattıdır. Auth uçlarında IP başına
  dakikada 10 istek. Fotoğraf ihbarın parçası olduğu için ayrı bir kotası yoktur.
- **İstek boyutu:** JSON gövdeleri için 64 KB; fotoğraflı uçlarda 6 MB (5 MB fotoğraf + alanlar).
  Content-Length sınırı aşıyorsa gövde okunmadan 413 döner.
- **Hata yanıtları:** Tüm hatalar `application/problem+json` biçimindedir ve makinece okunabilir bir `code`
  alanı taşır: `case_not_open`, `invalid_image`, `csrf_failed`, `rate_limited`, `storage_unavailable` (503),
  `database_unavailable` (503), `payload_too_large`, `not_found`. Frontend proxy'si API'ye ulaşamazsa
  `api_unreachable` (503) döner.
- **Zaman:** Tüm zamanlar UTC (`timestamptz`) saklanır. İstemci `datetime-local` değerini UTC ISO'ya çevirir;
  ekranda tarayıcının saat dilimiyle gösterilir.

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
    doğrular (başkası için 404). `Cache-Control: private, no-store`. Moderatör rolü ileride bu uca eklenebilir.
- **Tutarlılık:** Sıra şöyledir: depoya yaz → DB'ye commit et. DB adımı başarısız olursa nesne silinmeye
  çalışılır; silme de başarısız olursa `StorageKey` yapılandırılmış log olarak (EventId 4101) kaydedilir.
  DB commit'i istemcinin iptal token'ını kullanmaz, böylece commit sonrası bağlantı kopsa da görsel silinmez.
  Depo erişilemezse 503 `storage_unavailable` döner ve kayıt oluşmaz.

## API uçları

| Yöntem | Yol | Erişim |
| --- | --- | --- |
| GET | `/api/auth/csrf` | Herkes: antiforgery token'ı |
| POST | `/api/auth/register`, `/api/auth/login` | Herkes (CSRF + rate limit) |
| POST | `/api/auth/logout` | Oturum |
| GET | `/api/auth/me` | Oturum |
| POST | `/api/cases` (multipart) | Oturum |
| GET | `/api/cases/mine`, `/api/cases/{id}`, `/api/cases/{id}/sightings` | Sahip |
| PATCH | `/api/cases/{id}/status` (`Found` / `Closed`) | Sahip |
| PATCH | `/api/cases/{id}/sightings/{sightingId}/status` (`Relevant` / `Dismissed` / `Pending`) | Sahip |
| GET | `/api/cases/{id}/sightings/{sightingId}/photo` | Sahip |
| GET | `/api/public/cases/{publicId}` | Herkes |
| GET | `/api/public/cases/{publicId}/photo` | Herkes (yalnız ilan fotoğrafı) |
| POST | `/api/public/cases/{publicId}/sightings` (multipart) | Herkes (CSRF + rate limit + 6 MB) |
| GET | `/health/live`, `/health/ready` | Sağlık kontrolleri (yalnız API portunda) |

## Bilinen sınırlar

- **İstemci IP'si:** Next.js, gelen `X-Forwarded-For` başlığına dokunmaz. Frontend doğrudan internete
  açıksa bu değer sahtelenebilir ve IP bazlı limit atlatılabilir; vaka başına tavan yine de geçerlidir.
  Production'da frontend'in önünde bu başlığı gerçek istemci IP'siyle **ezen** bir ters proxy (nginx, Caddy
  vb.) olmalı ve TLS orada sonlanmalıdır. API'nin `ReverseProxy:TrustAllProxies` ayarı yalnız API'nin
  frontend dışında erişilemediği ağlarda açılmalıdır.
- **Rate limit sayaçları** bellek içindedir. Birden fazla API örneğinde dağıtık bir limiter (ör. Redis) gerekir.
- **OpenStreetMap karoları** geliştirme ve demo içindir. Yüksek trafikte OSM kullanım politikasına uygun
  bir karo sağlayıcısı seçilmelidir.
- Kayıtta e-posta doğrulaması ve şifre sıfırlama yok. "Bu e-posta ile zaten bir hesap var" mesajı hesap
  varlığını ele verir; ilk sürüm için bilinçli bir kolaylık.
- İlan fotoğrafı yalnız vaka açılırken eklenebilir; sonradan ekleme veya değiştirme ucu henüz yok.

## Sonraki sürümler

Bu üç iş bilinçli olarak bu turda uygulanmadı ve altyapıları eklenmedi:

1. **PostGIS ile aday vaka sıralaması:** Yeni bir ihbar ya da "bir hayvan gördüm" girişi için yakındaki
   açık vakaları `ST_DWithin` / `ST_Distance` (geography → metre) ve zaman yakınlığıyla sıralamak.
   Testler mesafenin metre cinsinden döndüğünü ve `EXPLAIN` çıktısında GiST indeksinin kullanıldığını doğrulamalı.
2. **Yeni ihbar bildirimi:** İhbar geldiğinde sahibe e-posta veya push bildirimi göndermek. Teslimatın
   güvenilir olması için outbox tablosu ve ayrı bir arka plan işleyicisi gerekir.
3. **Fotoğraf benzerliğiyle yeniden sıralama:** İlan ve ihbar fotoğraflarından görsel gömme (embedding)
   çıkarıp (ör. pgvector) aday listesini benzerlik skoruyla yeniden sıralamak.
