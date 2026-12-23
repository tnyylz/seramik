import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { MyBookingsClient } from "@/components/bookings/MyBookingsClient";
import { AccountShell } from "@/components/account/AccountShell";
import { getServerSession } from "@/lib/auth-server";

export default async function AccountBookingsPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();
  if (!session.authenticated) redirect(`/${locale}/giris`);

  const t = await getTranslations({ locale, namespace: "accountPage" });

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />
      <main className="flex-1">
        <AccountShell locale={locale} title={t("bookingsTab")}>
          <MyBookingsClient />
        </AccountShell>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
