import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";

export async function SiteFooter({ locale }: { locale: string }) {
  const t = await getTranslations({ locale, namespace: "footer" });
  const tNav = await getTranslations({ locale, namespace: "nav" });

  return (
    <footer className="bg-surface/60 border-t border-sage/30 mt-20">
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-12 grid grid-cols-1 md:grid-cols-3 gap-10">
        <div>
          <p className="font-serif text-2xl text-primary font-semibold mb-3">
            Toprak &amp; Sır
          </p>
          <p className="text-sm text-text-muted leading-relaxed max-w-sm">
            {t("brandDesc")}
          </p>
        </div>

        <div>
          <h3 className="font-serif text-base text-text font-semibold mb-3">
            {tNav("products")}
          </h3>
          <ul className="space-y-2 text-sm text-text-muted">
            <li><Link href="/urunler" className="hover:text-primary">{tNav("products")}</Link></li>
            <li><Link href="/ozel-siparis" className="hover:text-primary">{tNav("customOrder")}</Link></li>
            <li><Link href="/randevu" className="hover:text-primary">{tNav("booking")}</Link></li>
            <li><Link href="/hediye-ceki" className="hover:text-primary">{tNav("giftCard")}</Link></li>
          </ul>
        </div>

        <div>
          <h3 className="font-serif text-base text-text font-semibold mb-3">
            {t("legalTitle")}
          </h3>
          <ul className="space-y-2 text-sm text-text-muted mb-5">
            <li><Link href="/iletisim" className="hover:text-primary">{locale === "en" ? "Contact" : "İletişim"}</Link></li>
            <li><Link href="/kvkk" className="hover:text-primary">{t("kvkk")}</Link></li>
            <li><Link href="/mesafeli-satis" className="hover:text-primary">{t("distanceSales")}</Link></li>
          </ul>

          <a
            href="https://wa.me/905000000000"
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center gap-2 px-4 py-2 rounded-md bg-secondary text-text-on-primary text-sm font-medium hover:bg-secondary-dark transition-colors"
          >
            <span>{t("whatsapp")}</span>
          </a>
        </div>
      </div>

      <div className="border-t border-sage/30 py-4 text-center text-xs text-text-muted">
        © 2026 Toprak &amp; Sır · {t("copyright")}
      </div>
    </footer>
  );
}
