import type { Metadata } from "next";
import Image from "next/image";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { ProductCard } from "@/components/shop/ProductCard";
import { BLUR_PLACEHOLDER_DATA_URL, fetchProducts } from "@/lib/catalog-api";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "meta" });

  return {
    title: t("siteName"),
    description: t("siteDescription"),
    alternates: {
      canonical: `/${locale}`,
      languages: {
        tr: "/tr",
        en: "/en",
      },
    },
  };
}

export default async function HomePage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "home" });

  const featured = await fetchProducts({
    locale,
    sort: "sort_order",
    page: 1,
    pageSize: 4,
  });

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />

      <main className="flex-1">
        {/* Hero Bölümü */}
        <section className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-12 lg:py-20 grid grid-cols-1 lg:grid-cols-12 gap-10 items-center">
          <div className="lg:col-span-6 space-y-6">
            <p className="text-xs uppercase tracking-[0.2em] text-secondary font-sans font-medium">
              {t("heroEyebrow")}
            </p>
            <h1 className="font-serif text-4xl sm:text-5xl lg:text-6xl text-primary leading-tight">
              {t("heroTitle")}
            </h1>
            <p className="text-text-muted text-base sm:text-lg leading-relaxed max-w-xl font-sans">
              {t("heroSubtitle")}
            </p>
            <div className="flex flex-wrap gap-4 pt-2">
              <Link
                href="/urunler"
                className="px-6 py-3.5 rounded-md bg-primary text-text-on-primary font-sans font-medium hover:bg-primary-dark transition-colors"
              >
                {t("shopLink")}
              </Link>
              <Link
                href="/atolye"
                className="px-6 py-3.5 rounded-md border border-secondary text-secondary font-sans font-medium hover:bg-surface transition-colors"
              >
                {t("bookingLink")}
              </Link>
            </div>
          </div>

          <div className="lg:col-span-6">
            <div className="relative aspect-[4/3] rounded-2xl overflow-hidden bg-surface shadow-sm">
              <Image
                src="/images/hero-ceramic.jpg"
                alt={t("heroTitle")}
                fill
                priority
                sizes="(max-width: 1024px) 100vw, 50vw"
                placeholder="blur"
                blurDataURL={BLUR_PLACEHOLDER_DATA_URL}
                className="object-cover"
              />
            </div>
          </div>
        </section>

        {/* Öne Çıkan Parçalar (4 ürün kartı) */}
        <section className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-14 border-t border-sage/25">
          <div className="flex items-end justify-between gap-4 mb-8">
            <div>
              <h2 className="font-serif text-3xl text-primary">{t("featuredTitle")}</h2>
              <p className="text-sm text-text-muted font-sans mt-1">{t("featuredSubtitle")}</p>
            </div>
            <Link
              href="/urunler"
              className="text-sm font-sans font-medium text-secondary hover:text-primary underline underline-offset-4"
            >
              {t("seeAllProducts")}
            </Link>
          </div>

          {featured.items.length > 0 ? (
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-6">
              {featured.items.map((product) => (
                <ProductCard key={product.id} product={product} locale={locale} />
              ))}
            </div>
          ) : (
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-6">
              {[0, 1, 2, 3].map((idx) => (
                <Link
                  key={idx}
                  href="/urunler"
                  className="block rounded-lg overflow-hidden bg-white/60 border border-sage/25 p-4 hover:border-primary/40 transition-colors"
                >
                  <div className="aspect-[4/5] rounded-md bg-surface flex items-center justify-center font-serif text-sage-dark mb-4">
                    Toprak &amp; Sır
                  </div>
                  <div className="h-4 w-2/3 bg-surface rounded mb-2" />
                  <div className="h-4 w-1/3 bg-surface rounded" />
                </Link>
              ))}
            </div>
          )}
        </section>

        {/* Üç Hizmet Kartı */}
        <section className="bg-surface/45 border-y border-sage/25 py-16">
          <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
            <h2 className="font-serif text-3xl text-primary mb-10 text-center">
              {t("servicesTitle")}
            </h2>
            <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
              <div className="rounded-xl bg-background p-7 border border-sage/30 flex flex-col justify-between space-y-5">
                <div>
                  <h3 className="font-serif text-2xl text-primary mb-2">
                    {t("services.customTitle")}
                  </h3>
                  <p className="text-sm text-text-muted leading-relaxed">
                    {t("services.customDesc")}
                  </p>
                </div>
                <Link
                  href="/ozel-siparis"
                  className="inline-block text-sm font-sans font-medium text-secondary hover:text-primary underline underline-offset-4"
                >
                  {t("services.customCta")} →
                </Link>
              </div>

              <div className="rounded-xl bg-background p-7 border border-sage/30 flex flex-col justify-between space-y-5">
                <div>
                  <h3 className="font-serif text-2xl text-primary mb-2">
                    {t("services.bookingTitle")}
                  </h3>
                  <p className="text-sm text-text-muted leading-relaxed">
                    {t("services.bookingDesc")}
                  </p>
                </div>
                <Link
                  href="/atolye"
                  className="inline-block text-sm font-sans font-medium text-secondary hover:text-primary underline underline-offset-4"
                >
                  {t("services.bookingCta")} →
                </Link>
              </div>

              <div className="rounded-xl bg-background p-7 border border-sage/30 flex flex-col justify-between space-y-5">
                <div>
                  <h3 className="font-serif text-2xl text-primary mb-2">
                    {t("services.giftTitle")}
                  </h3>
                  <p className="text-sm text-text-muted leading-relaxed">
                    {t("services.giftDesc")}
                  </p>
                </div>
                <Link
                  href="/hediye-ceki"
                  className="inline-block text-sm font-sans font-medium text-secondary hover:text-primary underline underline-offset-4"
                >
                  {t("services.giftCta")} →
                </Link>
              </div>
            </div>
          </div>
        </section>

        {/* Atölye Güvence Şeridi */}
        <section className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 pb-12">
          <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
            {[
              {
                title: locale === "en" ? "1240°C Stoneware" : "1240°C Taş Seramik",
                desc: locale === "en" ? "Lead-free & food-safe glazes" : "Gıdaya uygun kurşunsuz sır",
              },
              {
                title: locale === "en" ? "Handcrafted" : "Yüzde 100 El İşçiliği",
                desc: locale === "en" ? "Small-batch wheel thrown" : "Çömlekçi çarkında tek tek",
              },
              {
                title: locale === "en" ? "Protected Shipping" : "Kırılma Garantili Kargo",
                desc: locale === "en" ? "Cushioned eco packaging" : "Özel petekli koruyucu paket",
              },
              {
                title: locale === "en" ? "Moda Studio" : "Moda Atölye Deneyimi",
                desc: locale === "en" ? "Weekly wheel workshops" : "Haftalık uygulamalı seanslar",
              },
            ].map((badge) => (
              <div
                key={badge.title}
                className="rounded-xl border border-sage/25 bg-white/70 px-4 py-3.5 text-center sm:text-left"
              >
                <p className="font-serif text-base text-primary font-medium">{badge.title}</p>
                <p className="text-xs text-text-muted font-sans mt-0.5">{badge.desc}</p>
              </div>
            ))}
          </div>
        </section>

        {/* Galeri Şeridi */}
        <section className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 pt-6 pb-10">
          <div className="flex items-end justify-between gap-4 mb-8">
            <div>
              <h2 className="font-serif text-3xl text-primary">{t("galleryTitle")}</h2>
              <p className="text-sm text-text-muted font-sans mt-1">{t("gallerySubtitle")}</p>
            </div>
            <Link
              href="/galeri"
              className="text-sm font-sans font-medium text-secondary hover:text-primary underline underline-offset-4"
            >
              {locale === "en" ? "View Gallery" : "Galeriyi Gör"} →
            </Link>
          </div>
          <div className="grid grid-cols-2 md:grid-cols-4 gap-4">
            {[
              { src: "/images/workshop-wheel.jpg", alt: "Çömlekçi çarkında şekillendirme" },
              { src: "/images/vase-cobalt.jpg", alt: "Kobalt mavi seramik vazo" },
              { src: "/images/plate-set.jpg", alt: "Adaçayı sırlı yemek tabakları" },
              { src: "/images/teapot-ceramic.jpg", alt: "Bambu saplı taş seramik demlik" },
            ].map((item) => (
              <Link
                key={item.src}
                href="/galeri"
                className="group relative aspect-square rounded-xl overflow-hidden bg-surface border border-sage/25"
              >
                <Image
                  src={item.src}
                  alt={item.alt}
                  fill
                  sizes="(max-width: 768px) 50vw, 25vw"
                  placeholder="blur"
                  blurDataURL={BLUR_PLACEHOLDER_DATA_URL}
                  className="object-cover group-hover:scale-105 transition-transform duration-500"
                />
              </Link>
            ))}
          </div>
        </section>
      </main>

      <SiteFooter locale={locale} />
    </div>
  );
}
