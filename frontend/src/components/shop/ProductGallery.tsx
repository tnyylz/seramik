"use client";

import { useState } from "react";
import Image from "next/image";
import { BLUR_PLACEHOLDER_DATA_URL, ProductImageDto } from "@/lib/catalog-api";

export function ProductGallery({
  images,
  productName,
  zoomHint,
  closeLabel,
}: {
  images: ProductImageDto[];
  productName: string;
  zoomHint: string;
  closeLabel: string;
}) {
  const [selectedIndex, setSelectedIndex] = useState(0);
  const [isZoomOpen, setIsZoomOpen] = useState(false);

  const activeImage = images[selectedIndex] ?? images[0];

  if (!activeImage) {
    return (
      <div className="aspect-[4/5] rounded-xl bg-surface flex items-center justify-center font-serif text-xl text-sage-dark">
        {productName}
      </div>
    );
  }

  return (
    <div className="space-y-4">
      <button
        type="button"
        onClick={() => setIsZoomOpen(true)}
        className="relative w-full aspect-[4/5] rounded-xl overflow-hidden bg-surface cursor-zoom-in group block focus-visible:ring-2 focus-visible:ring-primary"
        aria-label={zoomHint}
      >
        <Image
          src={activeImage.url800}
          alt={activeImage.altText || productName}
          fill
          priority
          sizes="(max-width: 1024px) 100vw, 50vw"
          placeholder="blur"
          blurDataURL={BLUR_PLACEHOLDER_DATA_URL}
          className="object-cover group-hover:scale-105 transition-transform duration-500"
        />
        <span className="absolute bottom-3 right-3 px-2.5 py-1 rounded-md bg-background/85 text-text text-xs font-sans">
          {zoomHint}
        </span>
      </button>

      {images.length > 1 && (
        <div className="grid grid-cols-5 gap-3">
          {images.map((img, idx) => (
            <button
              key={img.id}
              type="button"
              onClick={() => setSelectedIndex(idx)}
              className={`relative aspect-square rounded-md overflow-hidden border-2 transition-colors ${
                idx === selectedIndex ? "border-primary" : "border-transparent hover:border-sage"
              }`}
            >
              <Image
                src={img.url400}
                alt={img.altText || productName}
                fill
                sizes="120px"
                className="object-cover"
              />
            </button>
          ))}
        </div>
      )}

      {isZoomOpen && (
        <div
          role="dialog"
          aria-modal="true"
          className="fixed inset-0 z-50 bg-text/90 flex items-center justify-center p-4"
          onClick={() => setIsZoomOpen(false)}
        >
          <button
            type="button"
            onClick={() => setIsZoomOpen(false)}
            className="absolute top-5 right-5 px-4 py-2 rounded-md bg-background text-text text-sm font-sans hover:bg-surface"
          >
            {closeLabel}
          </button>
          <div
            className="relative w-full max-w-4xl aspect-[4/5] max-h-[88vh]"
            onClick={(e) => e.stopPropagation()}
          >
            <Image
              src={activeImage.url1600}
              alt={activeImage.altText || productName}
              fill
              sizes="90vw"
              className="object-contain"
            />
          </div>
        </div>
      )}
    </div>
  );
}
