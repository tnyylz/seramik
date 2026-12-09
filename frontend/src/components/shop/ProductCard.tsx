import Image from "next/image";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import {
  BLUR_PLACEHOLDER_DATA_URL,
  formatPrice,
  ProductListItemDto,
} from "@/lib/catalog-api";

export async function ProductCard({
  product,
  locale,
}: {
  product: ProductListItemDto;
  locale: string;
}) {
  const t = await getTranslations({ locale, namespace: "product" });

  const badgeText =
    product.productType === "unique"
      ? t("badgeUnique")
      : product.availableStock > 0
      ? t("badgeInStock")
      : product.preOrderEnabled
      ? t("badgePreOrder", { days: product.estimatedProductionDays ?? 14 })
      : t("badgeOutOfStock");

  const badgeTone =
    product.productType === "unique"
      ? "bg-primary text-text-on-primary"
      : product.availableStock > 0
      ? "bg-surface text-primary border border-sage/50"
      : product.preOrderEnabled
      ? "bg-secondary text-text-on-primary"
      : "bg-text-muted/20 text-text-muted";

  return (
    <Link
      href={`/urunler/${product.slug}`}
      className="group block rounded-lg overflow-hidden bg-white/60 border border-sage/25 hover:border-primary/40 transition-all"
    >
      <div className="relative aspect-[4/5] bg-surface overflow-hidden">
        {product.primaryImage ? (
          <Image
            src={product.primaryImage.url800}
            alt={product.primaryImage.altText || product.name}
            fill
            sizes="(max-width: 640px) 100vw, (max-width: 1024px) 50vw, 25vw"
            placeholder="blur"
            blurDataURL={BLUR_PLACEHOLDER_DATA_URL}
            className="object-cover group-hover:scale-105 transition-transform duration-500"
          />
        ) : (
          <div className="w-full h-full flex items-center justify-center text-sage-dark text-sm font-serif">
            Toprak &amp; Sır
          </div>
        )}

        <span
          className={`absolute top-3 left-3 px-2.5 py-1 rounded-full text-xs font-sans font-medium ${badgeTone}`}
        >
          {badgeText}
        </span>
      </div>

      <div className="p-4">
        <p className="text-xs text-text-muted font-sans mb-1">
          {product.categoryName}
        </p>
        <h3 className="font-serif text-lg text-text group-hover:text-primary transition-colors line-clamp-1">
          {product.name}
        </h3>
        <p className="mt-2 font-sans font-semibold text-primary">
          {formatPrice(product.basePrice, locale)}
        </p>
      </div>
    </Link>
  );
}
