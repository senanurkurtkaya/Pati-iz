"use client";

import { Alert, Button } from "@/components/ui";

export default function PublicCaseError({ retry }: { error: unknown; retry: () => void }) {
  return (
    <div className="flex flex-col gap-3">
      <Alert>İlan şu anda yüklenemedi. Lütfen biraz sonra tekrar deneyin.</Alert>
      <Button variant="secondary" onClick={() => retry()}>
        Tekrar dene
      </Button>
    </div>
  );
}
