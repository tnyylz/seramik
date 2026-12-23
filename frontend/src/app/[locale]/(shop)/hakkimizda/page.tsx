import { CmsPageView } from "@/components/content/CmsPageView";

export default async function AboutPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  return (
    <CmsPageView
      slug="hakkimizda"
      locale={locale}
      fallbackTitle={locale === "en" ? "About Us" : "Hakkımızda"}
      fallbackBody="Toprak & Sır el yapımı seramik atölyesi."
    />
  );
}
