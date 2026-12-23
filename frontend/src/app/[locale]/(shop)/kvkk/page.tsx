import { CmsPageView } from "@/components/content/CmsPageView";

export default async function KvkkPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  return (
    <CmsPageView
      slug="kvkk"
      locale={locale}
      fallbackTitle="KVKK Aydınlatma Metni"
      fallbackBody="Kişisel verilerin korunması politikası."
    />
  );
}
