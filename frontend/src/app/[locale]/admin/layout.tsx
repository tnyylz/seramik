import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { Link } from "@/i18n/routing";
import { getServerSession } from "@/lib/auth-server";

export const metadata: Metadata = {
  robots: {
    index: false,
    follow: false,
  },
  title: {
    template: "%s | Yönetim Paneli",
    default: "Yönetim Paneli",
  },
};

export default async function AdminLayout({
  children,
  params,
}: {
  children: React.ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();

  if (!session.authenticated || !session.user) {
    redirect(`/${locale}/giris`);
  }

  const isPrivileged =
    session.user.roles.includes("Admin") || session.user.roles.includes("Staff");

  if (!isPrivileged) {
    const t = await getTranslations({ locale, namespace: "accountPage" });
    return (
      <div className="min-h-screen bg-background flex items-center justify-center px-4">
        <div className="max-w-md bg-white/80 border border-sage/30 rounded-xl p-8 text-center space-y-4">
          <h1 className="font-serif text-3xl text-accent-dark">{t("forbiddenTitle")}</h1>
          <p className="text-sm text-text-muted">{t("forbiddenDesc")}</p>
          <Link
            href="/"
            className="inline-block px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm font-medium"
          >
            Toprak &amp; Sır
          </Link>
        </div>
      </div>
    );
  }

  if (session.user.requiresTwoFactorSetup) {
    redirect(`/${locale}/hesabim`);
  }

  return (
    <div className="min-h-screen bg-background font-sans">
      <header className="border-b border-sage/30 bg-surface/60 px-8 py-4 flex items-center justify-between">
        <span className="font-serif text-xl text-primary font-semibold">
          Toprak &amp; Sır · Yönetim
        </span>
        <Link href="/" className="text-sm text-secondary hover:text-primary underline">
          Vitrine Dön
        </Link>
      </header>
      <main className="p-8 max-w-7xl mx-auto">{children}</main>
    </div>
  );
}
