import { fetchGalleryItems } from "@/lib/content-server";

export default async function GalleryPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  const items = await fetchGalleryItems(locale);

  return (
    <div className="max-w-6xl mx-auto px-4 sm:px-6 py-12 space-y-8">
      <h1 className="font-serif text-4xl text-primary">{locale === "en" ? "Gallery" : "Galeri"}</h1>
      {items.length === 0 ? (
        <p className="text-sm text-text-muted">Henüz galeri öğesi bulunmuyor.</p>
      ) : (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-6">
          {items.map((g) => (
            <figure key={g.id} className="rounded-xl border border-sage/30 bg-white/80 overflow-hidden shadow-sm">
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img src={g.imageUrl} alt={g.title} className="h-64 w-full object-cover" />
              <figcaption className="p-4 space-y-1">
                <div className="font-serif text-lg text-primary">{g.title}</div>
                {g.caption && <p className="text-xs text-text-muted">{g.caption}</p>}
              </figcaption>
            </figure>
          ))}
        </div>
      )}
    </div>
  );
}
