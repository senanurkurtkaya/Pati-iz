"use client";

import { useSyncExternalStore } from "react";
import { CopyLinkButton } from "@/components/CopyLinkButton";

const subscribe = () => () => {};

/** Herkese açık ilan bağlantısı + WhatsApp ile paylaşım. */
export function ShareCase({ publicId, petName }: { publicId: string; petName: string }) {
  const origin = useSyncExternalStore(subscribe, () => window.location.origin, () => "");
  const url = `${origin}/kayip/${publicId}`;
  const message = `${petName} kayıp! Gördüyseniz lütfen bu bağlantıdan haber verin: ${url}`;
  const whatsappUrl = `https://wa.me/?text=${encodeURIComponent(message)}`;

  return (
    <div className="flex flex-col gap-3">
      <label htmlFor="share-url" className="text-sm font-medium text-stone-800">
        Paylaşım bağlantısı
      </label>
      <input
        id="share-url"
        readOnly
        value={url}
        onFocus={(e) => e.currentTarget.select()}
        className="w-full rounded-xl border border-stone-300 bg-stone-50 px-3 py-2 text-sm text-stone-800"
      />
      <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
        <a
          href={whatsappUrl}
          target="_blank"
          rel="noopener noreferrer"
          className="inline-flex min-h-11 items-center justify-center rounded-xl bg-[#25D366] px-4 py-2 text-sm font-semibold text-white hover:brightness-95"
        >
          WhatsApp&apos;ta paylaş
        </a>
        <CopyLinkButton url={url} />
      </div>
    </div>
  );
}
