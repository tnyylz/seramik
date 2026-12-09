"use client";

import { useState } from "react";
import {
  formatPrice,
  ProductDetailDto,
  ProductVariantDto,
} from "@/lib/catalog-api";

export function ProductPurchasePanel({
  product,
  locale,
  labels,
}: {
  product: ProductDetailDto;
  locale: string;
  labels: {
    selectVariant: string;
    addToCart: string;
    buyNow: string;
    comingSoonNote: string;
    badgeUnique: string;
    badgeInStock: string;
    badgePreOrder: string;
    badgeOutOfStock: string;
  };
}) {
  const [selectedVariant, setSelectedVariant] = useState<ProductVariantDto | null>(
    product.variants[0] ?? null
  );

  const activePrice = selectedVariant ? selectedVariant.price : product.basePrice;
  const activeStock = selectedVariant ? selectedVariant.availableStock : product.availableStock;

  const badgeText =
    product.productType === "unique"
      ? labels.badgeUnique
      : activeStock > 0
      ? labels.badgeInStock
      : product.preOrderEnabled
      ? labels.badgePreOrder.replace("{days}", String(product.estimatedProductionDays ?? 14))
      : labels.badgeOutOfStock;

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-3">
        <span className="inline-block px-3 py-1 rounded-full text-xs font-sans font-medium bg-surface text-primary border border-sage/40">
          {badgeText}
        </span>
      </div>

      <p className="font-sans text-3xl font-semibold text-primary">
        {formatPrice(activePrice, locale)}
      </p>

      {product.variants.length > 0 && (
        <div className="space-y-2.5">
          <p className="text-sm font-sans font-medium text-text">
            {labels.selectVariant}
          </p>
          <div className="flex flex-wrap gap-2.5">
            {product.variants.map((variant) => {
              const isSelected = selectedVariant?.id === variant.id;
              return (
                <button
                  key={variant.id}
                  type="button"
                  onClick={() => setSelectedVariant(variant)}
                  className={`px-3.5 py-2 rounded-md text-sm font-sans border transition-colors ${
                    isSelected
                      ? "border-primary bg-primary text-text-on-primary"
                      : "border-sage/50 bg-white/70 text-text hover:border-primary"
                  }`}
                >
                  {variant.optionValue}
                </button>
              );
            })}
          </div>
        </div>
      )}

      {/* Terrakota (#C8754A / bg-accent) yalnızca satın alma butonunda kullanılır; Faz 4'e kadar devre dışı */}
      <div className="space-y-3 pt-2">
        <div className="flex flex-col sm:flex-row gap-3">
          <button
            type="button"
            disabled
            aria-disabled="true"
            className="flex-1 px-6 py-3.5 rounded-md bg-accent text-white font-sans font-medium opacity-60 cursor-not-allowed"
          >
            {labels.addToCart}
          </button>
          <button
            type="button"
            disabled
            aria-disabled="true"
            className="flex-1 px-6 py-3.5 rounded-md border border-primary text-primary font-sans font-medium opacity-60 cursor-not-allowed"
          >
            {labels.buyNow}
          </button>
        </div>
        <p className="text-xs text-text-muted font-sans">
          {labels.comingSoonNote}
        </p>
      </div>
    </div>
  );
}
