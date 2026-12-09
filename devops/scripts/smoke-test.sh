#!/usr/bin/env bash
# Pati İz uçtan uca duman testi. Çalışan Compose ortamına karşı, tarayıcının kullandığı
# aynı-origin yoldan (frontend /api proxy'si) gider:
#   kayıt → giriş → fotoğraflı vaka → anonim fotoğraflı ihbar → erişim kontrolleri → inceleme → kapatma
#
# Kullanım:  ./devops/scripts/smoke-test.sh [http://localhost:3000]
set -euo pipefail

BASE="${1:-http://localhost:3000}"
WORK="$(mktemp -d)"
# curl -F dosyaları göreli yolla verilir (Windows/Git Bash'te mutlak /tmp yolları okunamıyor).
cd "$WORK"
OWNER="$WORK/owner.jar"; ANON="$WORK/anon.jar"; OTHER="$WORK/other.jar"
pass=0

ok()   { pass=$((pass + 1)); printf '  \033[32m✓\033[0m %s\n' "$1"; }
fail() { printf '  \033[31m✗\033[0m %s\n' "$1" >&2; exit 1; }
expect() { [ "$1" = "$2" ] && ok "$3 ($1)" || fail "$3: beklenen $2, gelen $1"; }
json() { sed -n "s/.*\"$1\":\"\{0,1\}\([^,\"}]*\)\"\{0,1\}.*/\1/p" | head -1; }
csrf() { curl -fsS -c "$1" -b "$1" "$BASE/api/auth/csrf" | json token; }

# 1x1 PNG ve geçersiz "fotoğraf"
printf '%s' 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==' \
  | base64 -d > "$WORK/pixel.png"
printf 'bu bir fotoğraf değil' > "$WORK/fake.jpg"
printf 'Kadıköy, Moda' > "$WORK/area.txt"
printf 'Moda sahilinde bankın altında gördüm' > "$WORK/note.txt"

EMAIL="smoke-$(date +%s)-$RANDOM@example.com"
NOW="$(date -u +%Y-%m-%dT%H:%M:%SZ)"

echo "Pati İz duman testi → $BASE"

echo "1) Kayıt ve giriş"
t=$(csrf "$OWNER")
code=$(curl -s -o /dev/null -w '%{http_code}' -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\",\"password\":\"gizliSifre1\"}" "$BASE/api/auth/register")
expect "$code" 201 "kayıt"
t=$(csrf "$OWNER")
curl -fsS -o /dev/null -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" "$BASE/api/auth/logout" -X POST
t=$(csrf "$OWNER")
code=$(curl -s -o /dev/null -w '%{http_code}' -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\",\"password\":\"gizliSifre1\"}" "$BASE/api/auth/login")
expect "$code" 200 "giriş"
code=$(curl -s -o /dev/null -w '%{http_code}' -b "$OWNER" "$BASE/api/auth/me")
expect "$code" 200 "oturum çerezi"

echo "2) Fotoğraflı vaka"
t=$(csrf "$OWNER")
code=$(curl -s -o "$WORK/bad.json" -w '%{http_code}' -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" \
  -F petName=Pamuk -F species=Cat -F "lastSeenAt=$NOW" -F latitude=40.98765 -F longitude=29.02543 \
  -F "areaName=<area.txt" -F "photo=@fake.jpg;type=image/jpeg" "$BASE/api/cases")
expect "$code" 400 "geçersiz fotoğraf reddedildi"
curl -fsS -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" \
  -F petName=Pamuk -F species=Cat -F "lastSeenAt=$NOW" -F latitude=40.98765 -F longitude=29.02543 \
  -F "areaName=<area.txt" -F "photo=@pixel.png;type=image/png" "$BASE/api/cases" > "$WORK/case.json"
CASE_ID=$(json id < "$WORK/case.json"); PUBLIC_ID=$(json publicId < "$WORK/case.json")
[ -n "$CASE_ID" ] && [ -n "$PUBLIC_ID" ] && ok "vaka açıldı ($PUBLIC_ID)" || fail "vaka açılamadı: $(cat "$WORK/case.json")"

echo "3) Anonim ziyaretçi"
curl -fsS "$BASE/api/public/cases/$PUBLIC_ID" > "$WORK/public.json"
grep -q '"ownerId"' "$WORK/public.json" && fail "public DTO ownerId içeriyor"
grep -q '40.98765' "$WORK/public.json" && fail "public DTO tam konum içeriyor"
ok "public DTO sahip bilgisi ve tam konum içermiyor"
grep -q 'Kadıköy, Moda' "$WORK/public.json" && ok "UTF-8 semt adı korunuyor" || fail "semt adı bozuk"
ctype=$(curl -s -o /dev/null -w '%{content_type}' "$BASE/api/public/cases/$PUBLIC_ID/photo")
expect "$ctype" image/webp "ilan fotoğrafı herkese açık (WebP)"
code=$(curl -s -o /dev/null -w '%{http_code}' "$BASE/kayip/$PUBLIC_ID")
expect "$code" 200 "public sayfa /kayip/$PUBLIC_ID"

at=$(csrf "$ANON")
code=$(curl -s -o "$WORK/sighting.json" -w '%{http_code}' -c "$ANON" -b "$ANON" -H "X-XSRF-TOKEN: $at" \
  -F "seenAt=$NOW" -F latitude=40.9901 -F longitude=29.0281 -F "note=<note.txt" \
  -F "photo=@pixel.png;type=image/png" "$BASE/api/public/cases/$PUBLIC_ID/sightings")
expect "$code" 201 "hesapsız fotoğraflı ihbar"
SIGHTING_ID=$(json id < "$WORK/sighting.json")
PHOTO="$BASE/api/cases/$CASE_ID/sightings/$SIGHTING_ID/photo"

code=$(curl -s -o /dev/null -w '%{http_code}' -b "$ANON" "$PHOTO")
expect "$code" 401 "anonim kişi ihbar fotoğrafını göremiyor"
code=$(curl -s -o /dev/null -w '%{http_code}' -b "$ANON" -H "X-XSRF-TOKEN: wrong" -X POST \
  -F "seenAt=$NOW" -F latitude=40.99 -F longitude=29.03 "$BASE/api/public/cases/$PUBLIC_ID/sightings")
expect "$code" 400 "CSRF token'ı olmadan yazma reddedildi"

echo "4) Başka hesap"
t=$(csrf "$OTHER")
curl -fsS -o /dev/null -c "$OTHER" -b "$OTHER" -H "X-XSRF-TOKEN: $t" -H 'Content-Type: application/json' \
  -d "{\"email\":\"other-$EMAIL\",\"password\":\"gizliSifre1\"}" "$BASE/api/auth/register"
expect "$(curl -s -o /dev/null -w '%{http_code}' -b "$OTHER" "$BASE/api/cases/$CASE_ID")" 404 "başka hesap vakayı göremiyor"
expect "$(curl -s -o /dev/null -w '%{http_code}' -b "$OTHER" "$BASE/api/cases/$CASE_ID/sightings")" 404 "başka hesap ihbarları göremiyor"
expect "$(curl -s -o /dev/null -w '%{http_code}' -b "$OTHER" "$PHOTO")" 404 "başka hesap ihbar fotoğrafını göremiyor"

echo "5) Sahip incelemesi ve kapatma"
expect "$(curl -s -o /dev/null -w '%{content_type}' -b "$OWNER" "$PHOTO")" image/webp "sahip ihbar fotoğrafını görüyor"
t=$(csrf "$OWNER")
code=$(curl -s -o /dev/null -w '%{http_code}' -b "$OWNER" -H "X-XSRF-TOKEN: $t" -H 'Content-Type: application/json' \
  -X PATCH -d '{"status":"Relevant"}' "$BASE/api/cases/$CASE_ID/sightings/$SIGHTING_ID/status")
expect "$code" 200 "ihbar 'İlgili' olarak işaretlendi"
code=$(curl -s -o /dev/null -w '%{http_code}' -b "$OWNER" -H "X-XSRF-TOKEN: $t" -H 'Content-Type: application/json' \
  -X PATCH -d '{"status":"Found"}' "$BASE/api/cases/$CASE_ID/status")
expect "$code" 200 "vaka 'Bulundu' olarak kapatıldı"
curl -fsS "$BASE/api/public/cases/$PUBLIC_ID" | grep -q '"status":"Found"' && ok "public sayfa bulunma durumunu gösteriyor" \
  || fail "public durum güncellenmedi"
code=$(curl -s -o "$WORK/closed.json" -w '%{http_code}' -b "$ANON" -H "X-XSRF-TOKEN: $at" \
  -F "seenAt=$NOW" -F latitude=40.99 -F longitude=29.03 "$BASE/api/public/cases/$PUBLIC_ID/sightings")
expect "$code" 409 "kapalı vakaya yeni ihbar reddedildi"
grep -q 'case_not_open' "$WORK/closed.json" && ok "409 ProblemDetails kodu: case_not_open" || fail "ProblemDetails eksik"

echo "Tamam: $pass kontrol geçti."
