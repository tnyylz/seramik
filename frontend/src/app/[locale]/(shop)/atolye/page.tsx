import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { fetchServicesServer } from "@/lib/bookings-api";
import { formatPrice } from "@/lib/catalog-api";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "workshopsPage" });
  return {
    title: t("title"),
    description: t("subtitle"),
    alternates: {
      canonical: `/${locale}/atolye`,
      languages: { tr: "/tr/atolye", en: "/en/atolye" },
    },
  };
}

export default async function WorkshopsPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "workshopsPage" });
  const services = await fetchServicesServer(locale);

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />

      <main className="flex-1 max-w-6xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-12 space-y-8">
        <div className="space-y-2 max-w-2xl">
          <h1 className="font-serif text-3xl sm:text-4xl text-primary">{t("title")}</h1>
          <p className="text-sm sm:text-base text-text-muted font-sans">{t("subtitle")}</p>
        </div>

        {services.length === 0 ? (
          <div className="bg-white/70 border border-sage/30 rounded-2xl p-10 text-center text-text-muted font-sans">
            {t("empty")}
          </div>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
            {services.map((srv) => {
              const paymentLabel =
                srv.paymentMode === "deposit"
                  ? t("paymentDeposit", {
                      amount:
                        srv.depositType === "percentage"
                          ? `%${srv.depositAmount ?? 0}`
                          : formatPrice(srv.depositAmount ?? 0, locale),
                    })
                  : srv.paymentMode === "none"
                  ? t("paymentNone")
                  : t("paymentFull");

              return (
                <article
                  key={srv.id}
                  className="bg-white/80 border border-sage/30 rounded-2xl p-6 flex flex-col justify-between space-y-5 hover:border-primary/50 transition-colors"
                >
                  <div className="space-y-3">
                    <div className="flex flex-wrap items-center justify-between gap-2 text-xs font-sans">
                      <span className="px-2.5 py-1 rounded-full bg-surface text-primary font-medium">
                        {paymentLabel}
                      </span>
                      <span className="text-text-muted">
                        {t("duration", { minutes: srv.durationMinutes })}
                      </span>
                    </div>

                    <h2 className="font-serif text-2xl text-primary leading-snug">{srv.name}</h2>

                    {srv.locationName && (
                      <p className="text-xs text-secondary font-sans">{srv.locationName}</p>
                    )}

                    {srv.description && (
                      <p className="text-sm text-text-muted leading-relaxed line-clamp-3">
                        {srv.description}
                      </p>
                    )}
                  </div>

                  <div className="pt-4 border-t border-sage/20 flex items-center justify-between gap-3">
                    <div>
                      <p className="font-serif text-xl text-primary">
                        {srv.price > 0 ? formatPrice(srv.price, locale) : paymentLabel}
                      </p>
                      <p className="text-xs text-text-muted">
                        {t("capacity", { count: srv.defaultCapacity })}
                      </p>
                    </div>
                    <Link
                      href={`/atolye/${srv.slug}`}
                      className="px-4 py-2.5 rounded-lg bg-primary text-text-on-primary text-sm font-sans font-medium hover:bg-primary-dark transition-colors"
                    >
                      {t("selectWorkshop")}
                    </Link>
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </main>

      <SiteFooter locale={locale} />
    </div>
  );
}
