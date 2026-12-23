import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { ServiceBookingClient } from "@/components/bookings/ServiceBookingClient";
import { fetchServiceBySlugServer } from "@/lib/bookings-api";
import { formatPrice } from "@/lib/catalog-api";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string; slug: string }>;
}): Promise<Metadata> {
  const { locale, slug } = await params;
  const service = await fetchServiceBySlugServer(slug, locale);
  if (!service) return {};
  return {
    title: service.metaTitle || service.name,
    description: service.metaDescription || service.description || undefined,
  };
}

export default async function WorkshopDetailPage({
  params,
}: {
  params: Promise<{ locale: string; slug: string }>;
}) {
  const { locale, slug } = await params;
  const service = await fetchServiceBySlugServer(slug, locale);
  if (!service) {
    notFound();
  }

  const t = await getTranslations({ locale, namespace: "workshopsPage" });

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />

      <main className="flex-1 max-w-6xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-10 space-y-8">
        <div className="space-y-3">
          <Link
            href="/atolye"
            className="text-xs font-sans text-secondary hover:text-primary underline underline-offset-4"
          >
            ← {t("title")}
          </Link>

          <div className="flex flex-wrap items-baseline justify-between gap-4">
            <h1 className="font-serif text-3xl sm:text-4xl text-primary">{service.name}</h1>
            <span className="font-serif text-2xl text-primary">
              {service.price > 0 ? formatPrice(service.price, locale) : t("paymentNone")}
            </span>
          </div>

          <div className="flex flex-wrap gap-3 text-xs font-sans text-text-muted">
            {service.locationName && (
              <span>
                {service.locationName}
                {service.locationAddress ? ` · ${service.locationAddress}, ${service.locationCity}` : ""}
              </span>
            )}
            <span>· {t("duration", { minutes: service.durationMinutes })}</span>
            <span>· {t("cancellationRule", { hours: service.cancellationHours })}</span>
            {service.requiresApproval && service.paymentMode === "none" && (
              <span>· {t("approvalNote")}</span>
            )}
          </div>

          {service.description && (
            <p className="text-sm sm:text-base text-text-muted max-w-3xl leading-relaxed">
              {service.description}
            </p>
          )}
        </div>

        <ServiceBookingClient service={service} />
      </main>

      <SiteFooter locale={locale} />
    </div>
  );
}
