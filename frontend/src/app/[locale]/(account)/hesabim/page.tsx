import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { AccountDashboard } from "@/components/account/AccountDashboard";
import { getServerSession } from "@/lib/auth-server";

export default async function AccountPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();

  if (!session.authenticated || !session.user) {
    redirect(`/${locale}/giris`);
  }

  const t = await getTranslations({ locale, namespace: "accountPage" });

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />
      <main className="flex-1 max-w-5xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-10 space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-4 border-b border-sage/25 pb-4">
          <h1 className="font-serif text-3xl text-primary">{t("title")}</h1>
          <nav className="flex flex-wrap gap-3 text-sm font-sans">
            <Link href="/hesabim" className="px-3 py-1.5 rounded-md bg-primary text-text-on-primary">
              {t("profileTab")}
            </Link>
            <Link href="/siparislerim" className="px-3 py-1.5 rounded-md bg-surface text-text hover:bg-sage/40">
              {t("ordersTab")}
            </Link>
            <Link href="/randevularim" className="px-3 py-1.5 rounded-md bg-surface text-text hover:bg-sage/40">
              {t("bookingsTab")}
            </Link>
            <Link href="/favoriler" className="px-3 py-1.5 rounded-md bg-surface text-text hover:bg-sage/40">
              {t("favoritesTab")}
            </Link>
          </nav>
        </div>

        <AccountDashboard user={session.user} />
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
