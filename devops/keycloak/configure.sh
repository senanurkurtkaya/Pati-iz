#!/bin/bash
# Realm içe aktarımının kapsamadığı, ortama bağlı ayarlar. Her `up`'ta çalışır ve aynı sonucu verir.
#  - Sosyal giriş kullanılmaz: önceki sürümlerden kalan Google kimlik sağlayıcısı varsa silinir.
#  - MODERATOR_EMAIL ve MODERATOR_PASSWORD tanımlıysa (yalnız yerel geliştirme) bu kullanıcı oluşturulur ve
#    'moderator' rolü verilir. Production'da moderatörler Keycloak yönetim konsolundan atanır; şifre .env'den
#    gelir, realm dosyasına yazılmaz.
set -euo pipefail

KCADM=/opt/keycloak/bin/kcadm.sh
REALM=pati-iz
export HOME=/tmp

$KCADM config credentials --server "$KEYCLOAK_URL" --realm master \
  --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null

if $KCADM get "identity-provider/instances/google" -r "$REALM" >/dev/null 2>&1; then
  $KCADM delete "identity-provider/instances/google" -r "$REALM"
  echo "Google kimlik sağlayıcısı kaldırıldı (sosyal giriş kullanılmıyor)."
fi

# Yönetim portalı (Faz 3). Realm dosyası yalnız ilk açılışta içe aktarıldığı için, önceden kurulmuş ortamlarda
# 'moderator' rolü ve 'pati-iz-admin-portal' istemcisi burada eklenir; sır ve adresler her çalışmada eşitlenir.
if ! $KCADM get roles/moderator -r "$REALM" >/dev/null 2>&1; then
  $KCADM create roles -r "$REALM" -s name=moderator \
    -s "description=Pati İz yönetim portalı: ilan bildirimlerini inceler, ilan kaldırır/geri alır." >/dev/null
  echo "'moderator' rolü eklendi."
fi

if [ -n "${ADMIN_PORTAL_CLIENT_SECRET:-}" ]; then
  portal="${ADMIN_PORTAL_BASE_URL:-http://localhost:3001}"
  cid=$($KCADM get clients -r "$REALM" -q clientId=pati-iz-admin-portal --fields id --format csv --noquotes | head -1)
  if [ -z "$cid" ]; then
    cat > /tmp/admin-portal-client.json <<JSON
{
  "clientId": "pati-iz-admin-portal",
  "name": "Pati İz Yönetim",
  "enabled": true,
  "protocol": "openid-connect",
  "publicClient": false,
  "clientAuthenticatorType": "client-secret",
  "standardFlowEnabled": true,
  "implicitFlowEnabled": false,
  "directAccessGrantsEnabled": false,
  "serviceAccountsEnabled": false,
  "frontchannelLogout": false,
  "defaultClientScopes": ["basic", "acr", "email", "web-origins"],
  "attributes": {
    "pkce.code.challenge.method": "S256",
    "require.pushed.authorization.requests": "true"
  },
  "protocolMappers": [{
    "name": "realm roles in id token",
    "protocol": "openid-connect",
    "protocolMapper": "oidc-usermodel-realm-role-mapper",
    "config": {
      "claim.name": "roles", "multivalued": "true", "jsonType.label": "String",
      "id.token.claim": "true", "access.token.claim": "false",
      "userinfo.token.claim": "false", "introspection.token.claim": "false"
    }
  }]
}
JSON
    $KCADM create clients -r "$REALM" -f /tmp/admin-portal-client.json >/dev/null
    cid=$($KCADM get clients -r "$REALM" -q clientId=pati-iz-admin-portal --fields id --format csv --noquotes | head -1)
    echo "Yönetim portalı istemcisi eklendi."
  fi
  $KCADM update "clients/$cid" -r "$REALM" -s "secret=$ADMIN_PORTAL_CLIENT_SECRET" \
    -s "redirectUris=[\"$portal/api/admin/auth/signin-oidc\"]" \
    -s "attributes.\"post.logout.redirect.uris\"=$portal/*"
  echo "Yönetim portalı istemcisi güncellendi ($portal)."
fi

if [ -n "${MODERATOR_EMAIL:-}" ] && [ -n "${MODERATOR_PASSWORD:-}" ]; then
  id=$($KCADM get users -r "$REALM" -q exact=true -q "username=$MODERATOR_EMAIL" --fields id --format csv --noquotes | head -1)
  if [ -z "$id" ]; then
    $KCADM create users -r "$REALM" -s "username=$MODERATOR_EMAIL" -s "email=$MODERATOR_EMAIL" \
      -s enabled=true -s emailVerified=true >/dev/null
    echo "Moderatör kullanıcısı oluşturuldu: $MODERATOR_EMAIL"
  fi
  $KCADM set-password -r "$REALM" --username "$MODERATOR_EMAIL" --new-password "$MODERATOR_PASSWORD"
  $KCADM add-roles -r "$REALM" --uusername "$MODERATOR_EMAIL" --rolename moderator
  echo "Moderatör rolü atandı: $MODERATOR_EMAIL"
else
  echo "MODERATOR_EMAIL tanımlı değil: geliştirme moderatörü oluşturulmadı."
fi
