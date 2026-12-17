import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { LocaleSwitcher } from "./LocaleSwitcher";
import { AuthNavStatus } from "./AuthNavStatus";

export async function SiteHeader({ locale }: { locale: string }) {
  const tAnn = await getTranslations({ locale, namespace: "announcement" });
  const tNav = await getTranslations({ locale, namespace: "nav" });

  return (
    <header className="sticky top-0 z-40 bg-background/95 backdrop-blur-sm border-b border-sage/30">
      {/* Üst duyuru şeridi */}
      <div className="bg-primary text-text-on-primary text-xs sm:text-sm py-2 px-4 text-center font-sans tracking-wide">
        {tAnn("text")}
      </div>

      {/* Ana navigasyon */}
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 h-16 flex items-center justify-between gap-4">
        <Link
          href="/"
          className="font-serif text-xl sm:text-2xl font-semibold text-primary tracking-tight shrink-0"
        >
          Toprak &amp; Sır
        </Link>

        <nav
          aria-label="Ana menü"
          className="hidden md:flex items-center gap-7 text-sm font-sans text-text"
        >
          <Link href="/urunler" className="hover:text-primary transition-colors">
            {tNav("products")}
          </Link>
          <Link href="/ozel-siparis" className="hover:text-primary transition-colors">
            {tNav("customOrder")}
          </Link>
          <Link href="/randevu" className="hover:text-primary transition-colors">
            {tNav("booking")}
          </Link>
          <Link href="/hediye-ceki" className="hover:text-primary transition-colors">
            {tNav("giftCard")}
          </Link>
          <Link href="/galeri" className="hover:text-primary transition-colors">
            {tNav("gallery")}
          </Link>
        </nav>

        <div className="flex items-center gap-3 sm:gap-4">
          <LocaleSwitcher currentLocale={locale} />
          <AuthNavStatus />

          <Link
            href="/favoriler"
            aria-label={tNav("favorites")}
            title={tNav("favorites")}
            className="p-2 rounded-full text-text hover:bg-surface hover:text-primary transition-colors"
          >
            <svg className="w-5 h-5" fill="none" stroke="currentColor" strokeWidth={1.6} viewBox="0 0 24 24" aria-hidden="true">
              <path strokeLinecap="round" strokeLinejoin="round" d="M21 8.25c0-2.485-2.099-4.5-4.688-4.5-1.935 0-3.597 1.126-4.312 2.733-.715-1.607-2.377-2.733-4.313-2.733C5.1 3.75 3 5.765 3 8.25c0 7.22 9 12 9 12s9-4.78 9-12z" />
            </svg>
          </Link>

          <Link
            href="/sepet"
            aria-label={tNav("cart")}
            title={tNav("cart")}
            className="p-2 rounded-full text-text hover:bg-surface hover:text-primary transition-colors"
          >
            <svg className="w-5 h-5" fill="none" stroke="currentColor" strokeWidth={1.6} viewBox="0 0 24 24" aria-hidden="true">
              <path strokeLinecap="round" strokeLinejoin="round" d="M15.75 10.5V6a3.75 3.75 0 10-7.5 0v4.5m11.356-1.993l1.263 12c.07.665-.45 1.243-1.119 1.243H4.25a1.125 1.125 0 01-1.12-1.243l1.264-12A1.125 1.125 0 015.513 7.5h12.974c.576 0 1.059.435 1.119 1.007z" />
            </svg>
          </Link>
        </div>
      </div>

      {/* Mobil alt gezinme şeridi */}
      <nav
        aria-label="Mobil menü"
        className="md:hidden border-t border-sage/20 px-4 py-2 flex items-center justify-between gap-3 overflow-x-auto text-xs font-sans text-text"
      >
        <Link href="/urunler" className="whitespace-nowrap hover:text-primary">{tNav("products")}</Link>
        <Link href="/ozel-siparis" className="whitespace-nowrap hover:text-primary">{tNav("customOrder")}</Link>
        <Link href="/randevu" className="whitespace-nowrap hover:text-primary">{tNav("booking")}</Link>
        <Link href="/hediye-ceki" className="whitespace-nowrap hover:text-primary">{tNav("giftCard")}</Link>
        <Link href="/galeri" className="whitespace-nowrap hover:text-primary">{tNav("gallery")}</Link>
      </nav>
    </header>
  );
}
