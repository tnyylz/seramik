import { Link } from "@/i18n/routing";

export default function AdminForbiddenPage() {
  return (
    <div className="max-w-md mx-auto my-16 bg-white/85 border border-sage/30 rounded-xl p-8 text-center space-y-4 shadow-sm">
      <p className="text-xs font-semibold uppercase tracking-widest text-accent-dark">403</p>
      <h1 className="font-serif text-3xl text-primary">Yetkisiz İşlem</h1>
      <p className="text-sm text-text-muted">
        Bu alan için gerekli yetkiye sahip değilsiniz.
      </p>
      <Link
        href="/admin"
        className="inline-block px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm font-medium hover:bg-primary-light"
      >
        Panele Dön
      </Link>
    </div>
  );
}
