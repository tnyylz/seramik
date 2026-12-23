import { Suspense } from "react";
import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { CustomOrdersDashboard } from "@/components/custom-orders/CustomOrdersDashboard";
import { AccountShell } from "@/components/account/AccountShell";
import { getServerSession } from "@/lib/auth-server";

export default async function MyCustomOrdersPage({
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
        <AccountShell locale={locale} title={t("customOrdersTab")}>
          <Suspense fallback={<p className="text-sm text-text-muted">...</p>}>
            <CustomOrdersDashboard />
          </Suspense>
        </AccountShell>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
