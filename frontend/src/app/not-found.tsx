import { Compass } from "lucide-react";
import { ButtonLink, EmptyState } from "@/components/ui";

export default function NotFound() {
  return (
    <div className="mx-auto max-w-xl py-8">
      <EmptyState
        icon={<Compass className="size-7" />}
        title="Sayfa bulunamadı"
        action={<ButtonLink href="/kayiplar">Kayıp ilanlarına göz at</ButtonLink>}
      >
        Bağlantı hatalı olabilir ya da ilan kaldırılmış olabilir.
      </EmptyState>
    </div>
  );
}
