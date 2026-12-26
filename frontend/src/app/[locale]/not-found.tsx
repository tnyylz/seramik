import { Link } from "@/i18n/routing";

export default function NotFoundPage() {
  return (
    <div className="min-h-screen bg-background text-text flex items-center justify-center px-4">
      <div className="max-w-md w-full rounded-2xl border border-sage/30 bg-white/85 p-8 text-center shadow-sm space-y-4">
        <p className="text-xs font-sans uppercase tracking-[0.2em] text-secondary font-semibold">
          404
        </p>
        <h1 className="font-serif text-3xl text-primary">
          Aradığınız Sayfa Bulunamadı
        </h1>
        <p className="text-sm text-text-muted font-sans leading-relaxed">
          Bağlantı değişmiş veya ürün satıştan kaldırılmış olabilir. Atölyemizin el yapımı koleksiyonuna göz atabilirsiniz.
        </p>
        <div className="flex flex-wrap justify-center gap-3 pt-2">
          <Link
            href="/"
            className="px-5 py-2.5 rounded-lg border border-primary text-primary text-sm font-medium hover:bg-surface transition-colors"
          >
            Ana Sayfa
          </Link>
          <Link
            href="/urunler"
            className="px-5 py-2.5 rounded-lg bg-primary text-text-on-primary text-sm font-medium hover:bg-primary/90 transition-colors"
          >
            Ürünleri İncele
          </Link>
        </div>
      </div>
    </div>
  );
}
