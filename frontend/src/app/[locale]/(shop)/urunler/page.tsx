import type { Metadata } from "next";
import { Suspense } from "react";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { ProductCard } from "@/components/shop/ProductCard";
import { fetchCategories, fetchProducts } from "@/lib/catalog-api";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "catalog" });

  return {
    title: t("title"),
    description: t("description"),
    alternates: {
      canonical: `/${locale}/urunler`,
      languages: {
        tr: "/tr/urunler",
        en: "/en/urunler",
      },
    },
  };
}

async function CatalogContent({
  locale,
  categorySlug,
  sort,
  page,
}: {
  locale: string;
  categorySlug?: string;
  sort: string;
  page: number;
}) {
  const t = await getTranslations({ locale, namespace: "catalog" });

  const [categories, paged] = await Promise.all([
    fetchCategories(locale),
    fetchProducts({ locale, categorySlug, sort, page, pageSize: 12 }),
  ]);

  const buildUrl = (next: { category?: string; sort?: string; page?: number }) => {
    const qs = new URLSearchParams();
    const cat = next.category !== undefined ? next.category : categorySlug;
    const srt = next.sort ?? sort;
    const pg = next.page ?? 1;
    if (cat) qs.set("category", cat);
    if (srt && srt !== "sort_order") qs.set("sort", srt);
    if (pg > 1) qs.set("page", String(pg));
    const queryStr = qs.toString();
    return queryStr ? `/urunler?${queryStr}` : "/urunler";
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-12">
      <div className="mb-10">
        <h1 className="font-serif text-3xl sm:text-4xl text-primary mb-2">
          {t("title")}
        </h1>
        <p className="text-text-muted font-sans text-sm sm:text-base">
          {t("description")}
        </p>
      </div>

      {/* Kategori Filtreleri ve Sıralama */}
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-4 pb-8 border-b border-sage/25">
        <div className="flex flex-wrap gap-2">
          <Link
            href={buildUrl({ category: "", page: 1 })}
            className={`px-3.5 py-1.5 rounded-full text-sm font-sans transition-colors ${
              !categorySlug
                ? "bg-primary text-text-on-primary"
                : "bg-surface text-text hover:bg-sage/40"
            }`}
          >
            {t("allCategories")}
          </Link>
          {categories.map((cat) => (
            <Link
              key={cat.id}
              href={buildUrl({ category: cat.slug, page: 1 })}
              className={`px-3.5 py-1.5 rounded-full text-sm font-sans transition-colors ${
                categorySlug === cat.slug
                  ? "bg-primary text-text-on-primary"
                  : "bg-surface text-text hover:bg-sage/40"
              }`}
            >
              {cat.name}
            </Link>
          ))}
        </div>

        <div className="flex items-center gap-2 text-sm font-sans">
          <span className="text-text-muted">{t("sortLabel")}:</span>
          {[
            { key: "sort_order", label: t("sortDefault") },
            { key: "newest", label: t("sortNewest") },
            { key: "price_asc", label: t("sortPriceAsc") },
            { key: "price_desc", label: t("sortPriceDesc") },
          ].map((opt) => (
            <Link
              key={opt.key}
              href={buildUrl({ sort: opt.key, page: 1 })}
              className={`px-2.5 py-1 rounded-md transition-colors ${
                sort === opt.key
                  ? "bg-secondary text-text-on-primary"
                  : "text-text-muted hover:bg-surface"
              }`}
            >
              {opt.label}
            </Link>
          ))}
        </div>
      </div>

      {/* Ürün Izgarası */}
      {paged.items.length > 0 ? (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-6 py-10">
          {paged.items.map((product) => (
            <ProductCard key={product.id} product={product} locale={locale} />
          ))}
        </div>
      ) : (
        <p className="py-16 text-center text-text-muted font-sans">
          {t("empty")}
        </p>
      )}

      {/* Sayfalama */}
      {paged.totalPages > 1 && (
        <div className="flex items-center justify-center gap-4 pt-6">
          {paged.page > 1 && (
            <Link
              href={buildUrl({ page: paged.page - 1 })}
              className="px-4 py-2 rounded-md border border-sage/50 text-sm font-sans hover:bg-surface"
            >
              {t("previousPage")}
            </Link>
          )}
          <span className="text-sm font-sans text-text-muted">
            {t("pageOf", { page: paged.page, total: paged.totalPages })}
          </span>
          {paged.page < paged.totalPages && (
            <Link
              href={buildUrl({ page: paged.page + 1 })}
              className="px-4 py-2 rounded-md border border-sage/50 text-sm font-sans hover:bg-surface"
            >
              {t("nextPage")}
            </Link>
          )}
        </div>
      )}
    </div>
  );
}

export default async function ProductsPage({
  params,
  searchParams,
}: {
  params: Promise<{ locale: string }>;
  searchParams: Promise<{ category?: string; sort?: string; page?: string }>;
}) {
  const { locale } = await params;
  const sp = await searchParams;
  const page = Math.max(1, Number.parseInt(sp.page ?? "1", 10) || 1);
  const sort = sp.sort ?? "sort_order";

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />
      <main className="flex-1">
        <Suspense fallback={<div className="max-w-7xl mx-auto px-4 py-12 text-text-muted">...</div>}>
          <CatalogContent
            locale={locale}
            categorySlug={sp.category}
            sort={sort}
            page={page}
          />
        </Suspense>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
