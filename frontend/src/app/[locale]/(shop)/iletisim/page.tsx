import type { Metadata } from "next";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { Link } from "@/i18n/routing";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  return {
    title: locale === "en" ? "Contact" : "İletişim",
    description:
      locale === "en"
        ? "Toprak & Sır ceramic studio contact and seller information."
        : "Toprak & Sır seramik atölyesi iletişim ve satıcı bilgileri.",
    alternates: {
      canonical: `/${locale}/iletisim`,
      languages: {
        tr: "/tr/iletisim",
        en: "/en/iletisim",
      },
    },
  };
}

export default async function ContactPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const isEn = locale === "en";

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />

      <main className="flex-1 max-w-5xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-12 space-y-10">
        <div>
          <p className="text-xs uppercase tracking-[0.2em] text-secondary font-sans mb-2">
            Toprak &amp; Sır
          </p>
          <h1 className="font-serif text-3xl sm:text-4xl text-primary">
            {isEn ? "Contact & Studio Information" : "İletişim ve Satıcı Bilgileri"}
          </h1>
          <p className="text-sm text-text-muted font-sans mt-2">
            {isEn
              ? "Reach our Moda studio for orders, custom pieces, and workshop inquiries."
              : "Siparişleriniz, özel üretim talepleriniz ve atölye seansları için bizimle iletişime geçebilirsiniz."}
          </p>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
          <div className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-3 text-sm font-sans">
            <h2 className="font-serif text-xl text-primary">
              {isEn ? "Studio & Legal Details" : "Satıcı & Atölye Bilgileri"}
            </h2>
            <p><span className="text-text-muted">{isEn ? "Trade Name" : "Ticari Unvan"}:</span> Toprak &amp; Sır Seramik Atölyesi</p>
            <p><span className="text-text-muted">{isEn ? "Address" : "Adres"}:</span> Caferağa Mah. Moda Cad. No: 42, Kadıköy / İstanbul</p>
            <p><span className="text-text-muted">{isEn ? "Email" : "E-posta"}:</span> atolye@topraksir.local</p>
            <p><span className="text-text-muted">{isEn ? "Phone" : "Telefon"}:</span> +90 (216) 000 00 00</p>
            <p><span className="text-text-muted">{isEn ? "Tax / MERSIS" : "Vergi Dairesi / MERSİS"}:</span> Kadıköy V.D. · 0000000000000001</p>
          </div>

          <div className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4 text-sm font-sans">
            <h2 className="font-serif text-xl text-primary">
              {isEn ? "Visiting Hours & Quick Links" : "Ziyaret Saatleri ve Hızlı İşlemler"}
            </h2>
            <p className="text-text-muted">
              {isEn
                ? "Tuesday – Sunday: 10:00 – 19:00 (Closed on Mondays)"
                : "Salı – Pazar: 10:00 – 19:00 (Pazartesi günleri atölye kapalıdır)"}
            </p>
            <div className="flex flex-wrap gap-3 pt-2">
              <Link
                href="/atolye"
                className="px-4 py-2 rounded-lg bg-primary text-text-on-primary text-xs font-medium hover:bg-primary/90"
              >
                {isEn ? "Book a Workshop" : "Atölye Randevusu Al"}
              </Link>
              <Link
                href="/ozel-siparis"
                className="px-4 py-2 rounded-lg border border-primary text-primary text-xs font-medium hover:bg-surface"
              >
                {isEn ? "Custom Order" : "Özel Sipariş Talebi"}
              </Link>
            </div>
          </div>
        </div>
      </main>

      <SiteFooter locale={locale} />
    </div>
  );
}
