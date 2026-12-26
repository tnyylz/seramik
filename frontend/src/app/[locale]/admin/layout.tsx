import type { Metadata } from "next";
import { Suspense } from "react";
import { redirect } from "next/navigation";
import { Link } from "@/i18n/routing";
import { getServerSession } from "@/lib/auth-server";
import { AdminShell } from "@/components/admin/AdminShell";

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

async function AdminSessionGate({
  children,
  locale,
}: {
  children: React.ReactNode;
  locale: string;
}) {
  const session = await getServerSession();

  if (!session.authenticated || !session.user) {
    redirect(`/${locale}/giris`);
  }

  const isPrivileged =
    session.user.roles.includes("Admin") || session.user.roles.includes("Staff");

  if (!isPrivileged) {
    return (
      <div className="min-h-screen bg-background flex items-center justify-center px-4">
        <div className="max-w-md bg-white/85 border border-sage/30 rounded-xl p-8 text-center space-y-4 shadow-sm">
          <p className="text-xs font-semibold uppercase tracking-widest text-accent-dark">403</p>
          <h1 className="font-serif text-3xl text-primary">Erişim Yetkiniz Yok</h1>
          <p className="text-sm text-text-muted">
            Bu sayfaya yalnızca yetkili yönetici ve personel hesapları erişebilir.
          </p>
          <Link
            href="/"
            className="inline-block px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm font-medium hover:bg-primary-light"
          >
            Vitrine Dön
          </Link>
        </div>
      </div>
    );
  }

  if (session.user.requiresTwoFactorSetup) {
    redirect(`/${locale}/hesabim`);
  }

  return <AdminShell user={session.user}>{children}</AdminShell>;
}

export default async function AdminLayout({
  children,
  params,
}: {
  children: React.ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;

  return (
    <Suspense
      fallback={
        <div className="min-h-screen bg-background flex items-center justify-center text-sm text-text-muted">
          Yönetim paneli yükleniyor...
        </div>
      }
    >
      <AdminSessionGate locale={locale}>{children}</AdminSessionGate>
    </Suspense>
  );
}
