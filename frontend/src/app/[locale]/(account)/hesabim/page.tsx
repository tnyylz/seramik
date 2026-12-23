import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { AccountDashboard } from "@/components/account/AccountDashboard";
import { AccountShell } from "@/components/account/AccountShell";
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
      <main className="flex-1">
        <AccountShell
          locale={locale}
          title={t("title")}
          subtitle={`${session.user.firstName} ${session.user.lastName} · ${session.user.email}`}
        >
          <AccountDashboard user={session.user} />
        </AccountShell>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
