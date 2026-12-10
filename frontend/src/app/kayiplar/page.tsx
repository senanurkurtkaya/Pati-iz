import type { Metadata } from "next";
import { LostPetGallery } from "@/features/cases/LostPetGallery";

export const metadata: Metadata = {
  title: "Kayıp ilanları",
  description: "Kaybolan kedi ve köpekler. Gördüğünüz bir hayvan varsa ilanına tıklayıp sahibine haber verin.",
};

export default function LostPetsPage() {
  return <LostPetGallery />;
}
