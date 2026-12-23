import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { CustomOrderForm } from "@/components/custom-orders/CustomOrderForm";
import { getServerSession } from "@/lib/auth-server";

export default async function CustomOrderPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();
  if (!session.authenticated) {
    redirect(`/${locale}/giris`);
  }

  const t = await getTranslations({ locale, namespace: "customOrdersPage" });

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />
      <main className="flex-1 max-w-3xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-12 space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="space-y-2">
            <h1 className="font-serif text-3xl sm:text-4xl text-primary">{t("title")}</h1>
            <p className="text-sm sm:text-base text-text-muted font-sans">{t("subtitle")}</p>
          </div>
          <Link
            href="/hesabim/ozel-siparisler"
            className="text-sm font-sans text-secondary hover:text-primary underline underline-offset-4"
          >
            {t("myRequestsTitle")} →
          </Link>
        </div>

        <CustomOrderForm />
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
