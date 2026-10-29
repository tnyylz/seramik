import type { Metadata } from "next";

/**
 * Admin paneli layout.
 * noindex: Arama motorları admin sayfalarını indekslemesin.
 * [locale]/layout.tsx'i miras alır (html, body, font değişkenleri oradan gelir).
 * TODO Phase 6: Admin kimlik doğrulama kontrolü buraya eklenecek.
 */
export const metadata: Metadata = {
  robots: {
    index: false,
    follow: false,
  },
  title: {
    template: "%s | Yönetim Paneli",
    default: "Yönetim Paneli",
  },
};

export default function AdminLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <div className="min-h-screen bg-background font-sans">
      {/* TODO Phase 6: Admin sidebar ve header buraya */}
      <div className="flex">
        <main className="flex-1 p-8">{children}</main>
      </div>
    </div>
  );
}
