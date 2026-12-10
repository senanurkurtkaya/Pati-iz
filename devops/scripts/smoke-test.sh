#!/usr/bin/env bash
# Pati İz uçtan uca duman testi. Çalışan Compose ortamına karşı, tarayıcının kullandığı
# aynı-origin yoldan (frontend /api proxy'si) gider:
#   Keycloak kaydı → e-posta doğrulama (Mailpit) → oturum → fotoğraflı vaka → düzenleme (version)
#   → anonim fotoğraflı ihbar (+ rızalı iletişim) → bildirim e-postası → erişim kontrolleri → inceleme → kapatma
#
# Kullanım:  ./devops/scripts/smoke-test.sh [http://localhost:3000] [http://localhost:58025] [http://localhost:58080]
set -euo pipefail

BASE="${1:-http://localhost:3000}"
MAILPIT="${2:-http://localhost:58025}"
KEYCLOAK="${3:-http://localhost:58080}"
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

# Worker'ın gönderdiği, alıcısı $1 ve konusu $2 içeren e-postanın metnini bekler (en fazla ~40 sn).
wait_mail() {
  local id=""
  for _ in $(seq 1 40); do
    id=$(curl -fsS -G "$MAILPIT/api/v1/search" --data-urlencode "query=to:\"$1\"${2:+ subject:\"$2\"}" \
      | sed -n 's/.*"messages":\[{"ID":"\([^"]*\)".*/\1/p')
    [ -n "$id" ] && break
    sleep 1
  done
  [ -n "$id" ] || return 1
  curl -fsS "$MAILPIT/api/v1/message/$id" | sed 's/\\u0026/\&/g'
}

# --- Keycloak (tarayıcı gibi) ---------------------------------------------------------------
# Her uygulama çerez kabının ($1) yanında aynı "tarayıcının" Keycloak çerezleri "$1.kc" dosyasında durur.
# kc_req: isteği yapar, gövdeyi page.html'e yazar, yönlendirme hedefini (varsa) basar.
kc_req() { local jar="$1"; shift; curl -s -o "$WORK/page.html" -w '%{redirect_url}' -c "$jar" -b "$jar" "$@"; }
# kc_follow: Keycloak içindeki yönlendirmeleri izler; Keycloak dışına (uygulamaya) giden ilk adresi basar.
kc_follow() {
  local jar="$1" next="$2"
  [ "${next#"$KEYCLOAK"}" != "$next" ] || { printf '%s' "$next"; return; }
  next=$(kc_req "$jar" "$next")
  while [ -n "$next" ] && [ "${next#"$KEYCLOAK"}" != "$next" ]; do next=$(kc_req "$jar" "$next"); done
  printf '%s' "$next"
}
form_action() { # $1 form id → page.html'deki formun action adresi
  tr '\n' ' ' < "$WORK/page.html" | grep -o "<form[^>]*id=\"$1\"[^>]*>" | sed -n 's/.*action="\([^"]*\)".*/\1/p' | sed 's/&amp;/\&/g'
}
# Keycloak uygulamaya döndüyse callback'i uygulama çerez kabıyla açar; /api/auth/me kodunu basar.
finish() { # $1 uygulama jar, $2 Keycloak'un döndüğü adres (boş olabilir)
  [ -n "$2" ] && curl -s -o /dev/null -c "$1" -b "$1" "$2"
  curl -s -o /dev/null -w '%{http_code}' -b "$1" "$BASE/api/auth/me"
}
start_flow() { # $1 jar, $2 /api/auth/... yolu → Keycloak adresi (API'nin 302'si)
  curl -s -o /dev/null -w '%{redirect_url}' -c "$1" -b "$1" "$BASE$2"
}

# Keycloak kayıt formu (yalnız e-posta). Keycloak 26.8, "Verify Email" açıkken şifreyi kayıt formunda değil
# e-posta doğrulandıktan sonra sorar (başkasının adresiyle hesap ele geçirmeye karşı). /api/auth/me kodunu basar.
signup() { # $1 jar, $2 e-posta
  local kc="$1.kc" action next
  rm -f "$kc"
  [ -z "$(kc_follow "$kc" "$(start_flow "$1" "/api/auth/register?returnUrl=%2Fpanel%2Fvakalar")")" ] || { echo "no-form"; return; }
  action=$(form_action kc-register-form); [ -n "$action" ] || { echo "no-register-form"; return; }
  next=$(kc_req "$kc" --data-urlencode "email=$2" "$action")
  [ -n "$next" ] && next=$(kc_follow "$kc" "$next")
  finish "$1" "$next"
}
# Keycloak'un gönderdiği doğrulama bağlantısını aynı tarayıcıda açar, istenen şifreyi belirler.
# /api/auth/me kodunu basar.
verify_from_mail() { # $1 jar, $2 e-posta
  local kc="$1.kc" body link next
  body=$(wait_mail "$2" "") || { echo "no-mail"; return; }
  link=$(printf '%s' "$body" | grep -o 'http[^" <>\\]*login-actions/action-token[^" <>\\]*' | head -1)
  [ -n "$link" ] || { echo "no-link"; return; }
  next=$(kc_follow "$kc" "$link")
  if [ -z "$next" ] && [ -z "$(form_action kc-passwd-update-form)" ]; then # "devam etmek için tıklayın" ara sayfası
    link=$(grep -o 'href="[^"]*"' "$WORK/page.html" | sed 's/href="\([^"]*\)"/\1/; s/&amp;/\&/g' \
      | grep -E 'login-actions|signin-oidc' | head -1)
    [ -n "$link" ] && next=$(kc_follow "$kc" "$link")
  fi
  action=$(form_action kc-passwd-update-form)
  if [ -z "$next" ] && [ -n "$action" ]; then
    next=$(kc_req "$kc" --data-urlencode "password-new=gizliSifre1" --data-urlencode "password-confirm=gizliSifre1" "$action")
    [ -n "$next" ] && next=$(kc_follow "$kc" "$next")
  fi
  finish "$1" "$next"
}
# Keycloak giriş formu (yeni tarayıcı oturumu). /api/auth/me kodunu basar.
login() { # $1 jar, $2 e-posta, $3 şifre
  local kc="$1.kc" action next
  rm -f "$kc"
  kc_follow "$kc" "$(start_flow "$1" "/api/auth/login?returnUrl=%2Fpanel%2Fvakalar")" > /dev/null
  action=$(form_action kc-form-login); [ -n "$action" ] || { echo "no-login-form"; return; }
  next=$(kc_req "$kc" --data-urlencode "username=$2" --data-urlencode "password=$3" "$action")
  [ -n "$next" ] && next=$(kc_follow "$kc" "$next")
  finish "$1" "$next"
}

# 1x1 PNG ve geçersiz "fotoğraf"
printf '%s' 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==' \
  | base64 -d > "$WORK/pixel.png"
printf 'bu bir fotoğraf değil' > "$WORK/fake.jpg"
printf 'Kadıköy, Moda' > "$WORK/area.txt"
printf 'Moda sahilinde bankın altında gördüm' > "$WORK/note.txt"

EMAIL="smoke-$(date +%s)-$RANDOM@example.com"
CONTACT="+90 555 $RANDOM 11"
NOW="$(date -u +%Y-%m-%dT%H:%M:%SZ)"

echo "Pati İz duman testi → $BASE (Mailpit: $MAILPIT)"

echo "1) Keycloak kaydı, e-posta doğrulama ve oturum"
code=$(curl -s -o /dev/null -w '%{http_code}' "$BASE/api/cases/mine")
expect "$code" 401 "oturumsuz istek 401 (Keycloak'a yönlendirme yok)"
loc=$(start_flow "$ANON" "/api/auth/login")
case "$loc" in "$KEYCLOAK/realms/pati-iz/protocol/openid-connect/auth?"*request_uri=*) ok "giriş Keycloak'a PAR ile yönlendiriyor" ;;
  *) fail "beklenmeyen giriş yönlendirmesi: $loc" ;; esac
case "$loc" in *code_challenge*|*redirect_uri*) fail "yetkilendirme parametreleri tarayıcı adresinde" ;; esac
rm -f "$ANON" "$ANON.kc"
expect "$(signup "$OWNER" "$EMAIL")" 401 "kayıt formu gönderildi, e-posta doğrulanmadan oturum yok"
# Doğrulanmamış hesabın henüz şifresi bile yoktur (Keycloak şifreyi doğrulamadan sonra sorar).
expect "$(login "$ANON" "$EMAIL" gizliSifre1)" 401 "doğrulanmamış hesap uygulamaya giremiyor"
rm -f "$ANON" "$ANON.kc"
expect "$(verify_from_mail "$OWNER" "$EMAIL")" 200 "Mailpit'teki Keycloak bağlantısıyla doğrulandı ve oturum açıldı"
grep -q 'patiiz.auth' "$OWNER" && ok "oturum çerezi yazıldı" || fail "patiiz.auth yok"
grep -q 'eyJ' "$OWNER" && fail "uygulama çerezlerinde token var"
ok "uygulama çerezlerinde token yok"
expect "$(login "$ANON" "$EMAIL" yanlisSifre9)" 401 "yanlış şifreyle oturum yok"
rm -f "$ANON" "$ANON.kc"

echo "2) Fotoğraflı vaka ve düzenleme"
t=$(csrf "$OWNER")
code=$(curl -s -o "$WORK/bad.json" -w '%{http_code}' -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" \
  -F petName=Pamuk -F species=Cat -F "lastSeenAt=$NOW" -F latitude=40.98765 -F longitude=29.02543 \
  -F "areaName=<area.txt" -F "photo=@fake.jpg;type=image/jpeg" "$BASE/api/cases")
expect "$code" 400 "geçersiz fotoğraf reddedildi"
curl -fsS -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" \
  -F petName=Pamuk -F species=Cat -F "lastSeenAt=$NOW" -F latitude=40.98765 -F longitude=29.02543 \
  -F "areaName=<area.txt" -F "photo=@pixel.png;type=image/png" "$BASE/api/cases" > "$WORK/case.json"
CASE_ID=$(json id < "$WORK/case.json"); PUBLIC_ID=$(json publicId < "$WORK/case.json")
VERSION=$(json version < "$WORK/case.json")
[ -n "$CASE_ID" ] && [ -n "$PUBLIC_ID" ] && ok "vaka açıldı ($PUBLIC_ID)" || fail "vaka açılamadı: $(cat "$WORK/case.json")"

edit() { # $1 version → HTTP kodu. Türkçe karakterli gövde dosyadan gider (Git Bash argüman kodlaması).
  printf '{"petName":"Pamuk Hanım","description":"Beyaz, mavi tasmalı","lastSeenAt":"%s","latitude":40.9880,"longitude":29.0260,"areaName":"Kadıköy, Moda","version":%s}' \
    "$NOW" "$1" > edit-body.json
  curl -s -o "$WORK/edit.json" -w '%{http_code}' -b "$OWNER" -H "X-XSRF-TOKEN: $t" \
    -H 'Content-Type: application/json; charset=utf-8' -X PATCH --data-binary @edit-body.json "$BASE/api/cases/$CASE_ID"
}
expect "$(edit "$VERSION")" 200 "vaka metni ve konumu güncellendi"
expect "$(edit "$VERSION")" 409 "eski version ile düzenleme reddedildi"
grep -q 'concurrency_conflict' "$WORK/edit.json" && ok "409 kodu: concurrency_conflict" || fail "ProblemDetails eksik"
OLD_PHOTO=$(json photoUrl < "$WORK/case.json")
NEW_PHOTO=$(curl -fsS -b "$OWNER" -H "X-XSRF-TOKEN: $t" -X PUT -F "photo=@pixel.png;type=image/png" \
  "$BASE/api/cases/$CASE_ID/photo" | json photoUrl)
[ -n "$NEW_PHOTO" ] && [ "$NEW_PHOTO" != "$OLD_PHOTO" ] && ok "ilan fotoğrafı değişti, URL sürümü yenilendi" \
  || fail "fotoğraf değiştirilemedi"

echo "3) Anonim ziyaretçi"
curl -fsS "$BASE/api/public/cases/$PUBLIC_ID" > "$WORK/public.json"
grep -q '"ownerId"' "$WORK/public.json" && fail "public DTO ownerId içeriyor"
grep -q '40.988' "$WORK/public.json" && fail "public DTO tam konum içeriyor"
ok "public DTO sahip bilgisi ve tam konum içermiyor"
grep -q 'Pamuk Hanım' "$WORK/public.json" && ok "düzenleme public sayfada görünüyor" || fail "düzenleme yansımadı"
grep -q 'Kadıköy, Moda' "$WORK/public.json" && ok "UTF-8 semt adı korunuyor" || fail "semt adı bozuk"
ctype=$(curl -s -o /dev/null -w '%{content_type}' "$BASE$NEW_PHOTO")
expect "$ctype" image/webp "ilan fotoğrafı herkese açık (WebP)"
code=$(curl -s -o /dev/null -w '%{http_code}' "$BASE/kayip/$PUBLIC_ID")
expect "$code" 200 "public sayfa /kayip/$PUBLIC_ID"

at=$(csrf "$ANON")
code=$(curl -s -o /dev/null -w '%{http_code}' -c "$ANON" -b "$ANON" -H "X-XSRF-TOKEN: $at" \
  -F "seenAt=$NOW" -F latitude=40.9901 -F longitude=29.0281 -F "contact=$CONTACT" \
  "$BASE/api/public/cases/$PUBLIC_ID/sightings")
expect "$code" 400 "rıza olmadan iletişim bilgisi reddedildi"
code=$(curl -s -o "$WORK/sighting.json" -w '%{http_code}' -c "$ANON" -b "$ANON" -H "X-XSRF-TOKEN: $at" \
  -F "seenAt=$NOW" -F latitude=40.9901 -F longitude=29.0281 -F "note=<note.txt" \
  -F "contact=$CONTACT" -F contactConsent=true \
  -F "photo=@pixel.png;type=image/png" "$BASE/api/public/cases/$PUBLIC_ID/sightings")
expect "$code" 201 "hesapsız, fotoğraflı ve rızalı iletişimli ihbar"
grep -q "$CONTACT" "$WORK/sighting.json" && fail "ihbar yanıtı iletişim bilgisini geri döndürüyor"
SIGHTING_ID=$(json id < "$WORK/sighting.json")
PHOTO="$BASE/api/cases/$CASE_ID/sightings/$SIGHTING_ID/photo"
curl -fsS "$BASE/api/public/cases/$PUBLIC_ID" | grep -q "$CONTACT" && fail "public DTO iletişim bilgisi içeriyor"
ok "iletişim bilgisi public yanıtlarda yok"

code=$(curl -s -o /dev/null -w '%{http_code}' -b "$ANON" "$PHOTO")
expect "$code" 401 "anonim kişi ihbar fotoğrafını göremiyor"
code=$(curl -s -o /dev/null -w '%{http_code}' -b "$ANON" -H "X-XSRF-TOKEN: wrong" -X POST \
  -F "seenAt=$NOW" -F latitude=40.99 -F longitude=29.03 "$BASE/api/public/cases/$PUBLIC_ID/sightings")
expect "$code" 400 "CSRF token'ı olmadan yazma reddedildi"

echo "4) Bildirim e-postası"
mail=$(wait_mail "$EMAIL" "ihbar") || fail "ihbar bildirimi gelmedi"
ok "sahibe yeni ihbar e-postası gitti"
printf '%s' "$mail" | grep -q "$CONTACT" && fail "bildirim e-postası iletişim bilgisi içeriyor"
printf '%s' "$mail" | grep -q '40.9901' && fail "bildirim e-postası konum içeriyor"
ok "bildirim e-postasında iletişim ve konum yok"

echo "5) Başka hesap"
OEMAIL="other-$EMAIL"
expect "$(signup "$OTHER" "$OEMAIL")" 401 "ikinci hesap kaydı"
expect "$(verify_from_mail "$OTHER" "$OEMAIL")" 200 "ikinci hesap doğrulandı ve oturum açtı"
expect "$(curl -s -o /dev/null -w '%{http_code}' -b "$OTHER" "$BASE/api/cases/$CASE_ID")" 404 "başka hesap vakayı göremiyor"
expect "$(curl -s -o /dev/null -w '%{http_code}' -b "$OTHER" "$BASE/api/cases/$CASE_ID/sightings")" 404 "başka hesap ihbarları göremiyor"
expect "$(curl -s -o /dev/null -w '%{http_code}' -b "$OTHER" "$PHOTO")" 404 "başka hesap ihbar fotoğrafını göremiyor"

echo "6) Bir hayvan gördüm araması"
curl -fsS "$BASE/api/public/candidate-cases?latitude=40.9901&longitude=29.0281&seenAt=$NOW&species=Cat" > "$WORK/candidates.json"
grep -q "\"publicId\":\"$PUBLIC_ID\"" "$WORK/candidates.json" && ok "yakındaki açık ilan aday listesinde" || fail "ilan aday listesinde yok: $(cat "$WORK/candidates.json")"
grep -q '"approximateDistanceKm":0.5' "$WORK/candidates.json" && ok "mesafe 0,5 km'ye yuvarlanmış" || fail "mesafe yuvarlanmamış"
grep -q '40.988\|latitude' "$WORK/candidates.json" && fail "aday yanıtı konum içeriyor"
ok "aday yanıtında konum yok"

echo "7) Sahip incelemesi ve kapatma"
expect "$(curl -s -o /dev/null -w '%{content_type}' -b "$OWNER" "$PHOTO")" image/webp "sahip ihbar fotoğrafını görüyor"
curl -fsS -b "$OWNER" "$BASE/api/cases/$CASE_ID/sightings" | grep -q "$CONTACT" \
  && ok "sahip ihbarcının iletişim bilgisini görüyor" || fail "sahip iletişim bilgisini göremiyor"
t=$(csrf "$OWNER")
code=$(curl -s -o /dev/null -w '%{http_code}' -b "$OWNER" -H "X-XSRF-TOKEN: $t" -H 'Content-Type: application/json' \
  -X PATCH -d '{"enabled":false}' "$BASE/api/cases/$CASE_ID/notifications")
expect "$code" 200 "ihbar bildirimleri kapatıldı"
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

grep -q "\"publicId\":\"$PUBLIC_ID\"" <(curl -fsS "$BASE/api/public/candidate-cases?latitude=40.9901&longitude=29.0281&seenAt=$NOW") \
  && fail "kapalı ilan aday listesinde" || ok "kapalı ilan aday listesinden çıktı"

echo "8) Çıkış"
t=$(csrf "$OWNER")
curl -fsS -c "$OWNER" -b "$OWNER" -H "X-XSRF-TOKEN: $t" -X POST "$BASE/api/auth/logout" > "$WORK/logout.json"
grep -q "$KEYCLOAK/realms/pati-iz/protocol/openid-connect/logout?" "$WORK/logout.json" \
  && ok "çıkış Keycloak oturum kapatma adresini döndü" || fail "logoutUrl yok: $(cat "$WORK/logout.json")"
expect "$(curl -s -o /dev/null -w '%{http_code}' -b "$OWNER" "$BASE/api/auth/me")" 401 "çıkıştan sonra oturum yok"

echo "Tamam: $pass kontrol geçti."
