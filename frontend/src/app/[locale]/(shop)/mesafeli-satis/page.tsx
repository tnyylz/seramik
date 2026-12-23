import { CmsPageView } from "@/components/content/CmsPageView";

export default async function DistanceSalesPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  return (
    <CmsPageView
      slug="mesafeli-satis"
      locale={locale}
      fallbackTitle="Mesafeli Satış Sözleşmesi"
      fallbackBody="Mesafeli satış sözleşmesi metni."
    />
  );
}
