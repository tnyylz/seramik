import { CmsPageView } from "@/components/content/CmsPageView";

export default async function FaqPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  return (
    <CmsPageView
      slug="sss"
      locale={locale}
      fallbackTitle={locale === "en" ? "FAQ" : "Sıkça Sorulan Sorular"}
      fallbackBody="Sorularınız ve yanıtları yakında burada yer alacaktır."
    />
  );
}
