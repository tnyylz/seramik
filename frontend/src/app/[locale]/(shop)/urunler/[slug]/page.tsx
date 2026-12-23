import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { ProductGallery } from "@/components/shop/ProductGallery";
import { ProductPurchasePanel } from "@/components/shop/ProductPurchasePanel";
import { ProductReviewsSection } from "@/components/shop/ProductReviewsSection";
import { ProductRecommendations } from "@/components/shop/ProductRecommendations";
import { fetchProductBySlug } from "@/lib/catalog-api";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string; slug: string }>;
}): Promise<Metadata> {
  const { locale, slug } = await params;
  const product = await fetchProductBySlug(slug, locale);

  if (!product) {
    return { title: "Toprak & Sır" };
  }

  return {
    title: product.metaTitle || product.name,
    description: product.metaDescription || product.description || undefined,
    alternates: {
      canonical: `/${locale}/urunler/${product.slug}`,
      languages: {
        tr: `/tr/urunler/${product.slug}`,
        en: `/en/urunler/${product.slug}`,
      },
    },
  };
}

export default async function ProductDetailPage({
  params,
}: {
  params: Promise<{ locale: string; slug: string }>;
}) {
  const { locale, slug } = await params;
  const product = await fetchProductBySlug(slug, locale);

  if (!product) {
    notFound();
  }

  const t = await getTranslations({ locale, namespace: "product" });
  const tNav = await getTranslations({ locale, namespace: "nav" });

  const jsonLd = {
    "@context": "https://schema.org",
    "@type": "Product",
    name: product.name,
    description: product.description ?? undefined,
    image: product.images.map((i) => i.url800),
    offers: {
      "@type": "Offer",
      priceCurrency: product.currency || "TRY",
      price: product.basePrice,
      availability:
        product.availableStock > 0 || product.preOrderEnabled
          ? "https://schema.org/InStock"
          : "https://schema.org/OutOfStock",
    },
  };

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <script
        type="application/ld+json"
        dangerouslySetInnerHTML={{ __html: JSON.stringify(jsonLd) }}
      />
      <SiteHeader locale={locale} />

      <main className="flex-1 max-w-7xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-10 lg:py-16">
        <nav aria-label="Breadcrumb" className="text-xs font-sans text-text-muted mb-8 flex gap-2">
          <Link href="/urunler" className="hover:text-primary">{tNav("products")}</Link>
          <span>/</span>
          <Link href={`/urunler?category=${product.categorySlug}`} className="hover:text-primary">
            {product.categoryName}
          </Link>
          <span>/</span>
          <span className="text-text">{product.name}</span>
        </nav>

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-10 lg:gap-14 items-start">
          <div className="lg:col-span-6">
            <ProductGallery
              images={product.images}
              productName={product.name}
              zoomHint={t("zoomHint")}
              closeLabel={t("closeZoom")}
            />
          </div>

          <div className="lg:col-span-6 space-y-8">
            <div>
              <p className="text-xs uppercase tracking-widest text-secondary font-sans mb-2">
                {product.categoryName}
              </p>
              <h1 className="font-serif text-3xl sm:text-4xl text-primary leading-tight">
                {product.name}
              </h1>
            </div>

            <ProductPurchasePanel
              product={product}
              locale={locale}
              labels={{
                selectVariant: t("selectVariant"),
                addToCart: t("addToCart"),
                buyNow: t("buyNow"),
                comingSoonNote: t("comingSoonNote"),
                badgeUnique: t("badgeUnique"),
                badgeInStock: t("badgeInStock"),
                badgePreOrder: t("badgePreOrder", {
                  days: product.estimatedProductionDays ?? 14,
                }),
                badgeOutOfStock: t("badgeOutOfStock"),
              }}
            />

            {product.description && (
              <div className="pt-6 border-t border-sage/25 space-y-2">
                <h2 className="font-serif text-xl text-text">{t("description")}</h2>
                <p className="text-sm sm:text-base text-text-muted leading-relaxed whitespace-pre-line font-sans">
                  {product.description}
                </p>
              </div>
            )}

            {product.tags.length > 0 && (
              <div className="pt-4 flex flex-wrap gap-2">
                {product.tags.map((tag) => (
                  <span
                    key={tag}
                    className="px-2.5 py-1 rounded-full bg-surface text-xs text-text-muted font-sans"
                  >
                    #{tag}
                  </span>
                ))}
              </div>
            )}
          </div>
        </div>

        <ProductReviewsSection productId={product.id} locale={locale} />
        <ProductRecommendations productId={product.id} locale={locale} />
      </main>

      <SiteFooter locale={locale} />
    </div>
  );
}
