#!/bin/sh
# MinIO ilk kurulumu. Her `docker compose up` ile tekrar çalışır ve aynı sonucu üretir (idempotent).
#  - Özel bucket'ı oluşturur, anonim erişimi kapatır.
#  - Uygulama için yalnız bu bucket'a erişebilen ayrı bir kullanıcı ve politika tanımlar
#    (API, MinIO root kimlik bilgilerini kullanmaz).
set -eu

: "${MINIO_BUCKET:?}" "${MINIO_APP_ACCESS_KEY:?}" "${MINIO_APP_SECRET_KEY:?}"

echo "MinIO hazır olana kadar bekleniyor..."
i=0
until mc ready local >/dev/null 2>&1; do
  i=$((i + 1))
  if [ "$i" -gt 30 ]; then
    echo "MinIO'ya ulaşılamadı" >&2
    exit 1
  fi
  sleep 2
done

mc mb --ignore-existing "local/${MINIO_BUCKET}"
mc anonymous set none "local/${MINIO_BUCKET}"

# Container her çalıştırmada sıfırdan başlar; dosya kalıcı değildir.
policy_file="/tmp/pati-iz-app-policy.json"
cat > "$policy_file" <<JSON
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": ["s3:GetBucketLocation", "s3:ListBucket"],
      "Resource": ["arn:aws:s3:::${MINIO_BUCKET}"]
    },
    {
      "Effect": "Allow",
      "Action": ["s3:GetObject", "s3:PutObject", "s3:DeleteObject"],
      "Resource": ["arn:aws:s3:::${MINIO_BUCKET}/*"]
    }
  ]
}
JSON

mc admin policy create local pati-iz-app "$policy_file"
mc admin user add local "${MINIO_APP_ACCESS_KEY}" "${MINIO_APP_SECRET_KEY}"

# İmajda grep yok; kabuk desen eşlemesi kullanılır.
user_info="$(mc admin user info local "${MINIO_APP_ACCESS_KEY}")"
case "$user_info" in
  *pati-iz-app*) echo "Politika zaten bağlı." ;;
  *) mc admin policy attach local pati-iz-app --user "${MINIO_APP_ACCESS_KEY}" ;;
esac

echo "MinIO kurulumu tamam: bucket=${MINIO_BUCKET} (özel)"
