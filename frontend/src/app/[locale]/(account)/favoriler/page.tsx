import { redirect } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { getServerSession } from "@/lib/auth-server";

export default async function FavoritesPage({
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
      <main className="flex-1 max-w-5xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-12">
        <h1 className="font-serif text-3xl text-primary mb-6">{t("favoritesTab")}</h1>
        <div className="bg-white/70 border border-sage/30 rounded-xl p-10 text-center text-text-muted font-sans">
          {t("emptyFavorites")}
        </div>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
