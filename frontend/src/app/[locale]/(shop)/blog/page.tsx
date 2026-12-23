import { Link } from "@/i18n/routing";
import { fetchBlogList } from "@/lib/content-server";

export default async function BlogListPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  const posts = await fetchBlogList(locale);

  return (
    <div className="max-w-5xl mx-auto px-4 sm:px-6 py-12 space-y-8">
      <h1 className="font-serif text-4xl text-primary">Blog</h1>
      {posts.length === 0 ? (
        <p className="text-sm text-text-muted">Henüz yayınlanmış yazı bulunmuyor.</p>
      ) : (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-6">
          {posts.map((p) => (
            <Link
              key={p.id}
              href={`/blog/${p.slug}`}
              className="group rounded-xl border border-sage/30 bg-white/80 overflow-hidden shadow-sm hover:border-primary transition-colors"
            >
              {p.coverUrl && (
                // eslint-disable-next-line @next/next/no-img-element
                <img src={p.coverUrl} alt={p.title} className="h-48 w-full object-cover" />
              )}
              <div className="p-5 space-y-2">
                <h2 className="font-serif text-xl text-primary group-hover:underline">{p.title}</h2>
                {p.excerpt && <p className="text-xs text-text-muted line-clamp-3">{p.excerpt}</p>}
              </div>
            </Link>
          ))}
        </div>
      )}
    </div>
  );
}
