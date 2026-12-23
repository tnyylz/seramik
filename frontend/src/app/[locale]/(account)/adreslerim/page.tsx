import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { AccountShell } from "@/components/account/AccountShell";
import { AddressesClient } from "@/components/account/AddressesClient";
import { getServerSession } from "@/lib/auth-server";

export default async function AddressesPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();
  if (!session.authenticated) redirect(`/${locale}/giris`);

  const t = await getTranslations({ locale, namespace: "addressesPage" });

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />
      <main className="flex-1">
        <AccountShell locale={locale} title={t("title")}>
          <AddressesClient />
        </AccountShell>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
