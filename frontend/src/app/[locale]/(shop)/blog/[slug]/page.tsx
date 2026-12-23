import { notFound } from "next/navigation";
import { Link } from "@/i18n/routing";
import { fetchBlogPost } from "@/lib/content-server";

export default async function BlogDetailPage({
  params,
}: {
  params: Promise<{ locale: string; slug: string }>;
}) {
  const { locale, slug } = await params;
  const post = await fetchBlogPost(slug, locale);
  if (!post) notFound();

  return (
    <article className="max-w-3xl mx-auto px-4 sm:px-6 py-12 space-y-6">
      <Link href="/blog" className="text-xs text-secondary hover:underline">
        ← Blog
      </Link>
      <h1 className="font-serif text-4xl text-primary">{post.title}</h1>
      {post.coverUrl && (
        // eslint-disable-next-line @next/next/no-img-element
        <img src={post.coverUrl} alt={post.title} className="w-full max-h-96 object-cover rounded-xl" />
      )}
      <div
        className="prose prose-sm sm:prose-base max-w-none text-text leading-relaxed space-y-4 [&_h1]:font-serif [&_h2]:font-serif [&_h3]:font-serif [&_a]:text-secondary [&_a]:underline [&_ul]:list-disc [&_ul]:pl-5"
        dangerouslySetInnerHTML={{ __html: post.renderedHtml }}
      />
    </article>
  );
}
