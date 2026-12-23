import { fetchCmsPage } from "@/lib/content-server";

export async function CmsPageView({
  slug,
  locale,
  fallbackTitle,
  fallbackBody,
}: {
  slug: string;
  locale: string;
  fallbackTitle: string;
  fallbackBody: string;
}) {
  const page = await fetchCmsPage(slug, locale);

  return (
    <article className="max-w-3xl mx-auto px-4 sm:px-6 py-12 space-y-6">
      <h1 className="font-serif text-4xl text-primary">{page?.title ?? fallbackTitle}</h1>
      {page?.renderedHtml ? (
        <div
          className="prose prose-sm sm:prose-base max-w-none text-text leading-relaxed space-y-4 [&_h1]:font-serif [&_h2]:font-serif [&_h3]:font-serif [&_a]:text-secondary [&_a]:underline [&_ul]:list-disc [&_ul]:pl-5"
          dangerouslySetInnerHTML={{ __html: page.renderedHtml }}
        />
      ) : (
        <p className="text-text-muted leading-relaxed">{fallbackBody}</p>
      )}
    </article>
  );
}
