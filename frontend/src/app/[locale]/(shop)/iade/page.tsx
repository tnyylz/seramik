import { CmsPageView } from "@/components/content/CmsPageView";

export default async function RefundPolicyPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  return (
    <CmsPageView
      slug="iade"
      locale={locale}
      fallbackTitle="İptal ve İade Koşulları"
      fallbackBody="İptal ve iade koşulları metni."
    />
  );
}
