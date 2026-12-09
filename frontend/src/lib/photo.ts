/** İstemci tarafı ön kontrol: kullanıcıya hızlı geri bildirim içindir; asıl doğrulama API'dedir. */
export const MAX_PHOTO_BYTES = 5 * 1024 * 1024;
export const ACCEPTED_PHOTO_TYPES = ["image/jpeg", "image/png", "image/webp"];

export function validatePhoto(file: File): string | null {
  if (!ACCEPTED_PHOTO_TYPES.includes(file.type)) return "Yalnızca JPEG, PNG veya WebP fotoğraf yükleyebilirsiniz.";
  if (file.size > MAX_PHOTO_BYTES) return "Fotoğraf en fazla 5 MB olabilir.";
  if (file.size === 0) return "Fotoğraf dosyası boş.";
  return null;
}
