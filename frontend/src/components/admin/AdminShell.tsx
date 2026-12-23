"use client";

import React, { useState } from "react";
import { usePathname } from "next/navigation";
import { Link } from "@/i18n/routing";
import type { UserInfoDto } from "@/lib/auth-api";
import { ToastProvider } from "./ToastProvider";

interface NavItem {
  label: string;
  href?: string;
  active: boolean;
  adminOnly?: boolean;
}

const NAV_ITEMS: NavItem[] = [
  { label: "Panel", href: "/admin", active: true },
  { label: "Ürünler", href: "/admin/urunler", active: true },
  { label: "Kategoriler", href: "/admin/kategoriler", active: true },
  { label: "Koleksiyonlar", href: "/admin/koleksiyonlar", active: true },
  { label: "İndirimler", href: "/admin/indirimler", active: true },
  { label: "Siparişler", href: "/admin/siparisler", active: true },
  { label: "İadeler", href: "/admin/iadeler", active: true, adminOnly: true },
  { label: "Ödemeler", href: "/admin/odemeler", active: true },
  { label: "Özel Siparişler", href: "/admin/ozel-siparisler", active: true },
  { label: "Randevular", href: "/admin/randevular", active: true },
  { label: "Seans Takvimi", href: "/admin/seanslar", active: true },
  { label: "Hizmetler", href: "/admin/hizmetler", active: true },
  { label: "Mekânlar", href: "/admin/mekanlar", active: true },
  { label: "Yorumlar", href: "/admin/yorumlar", active: true },
  { label: "İçerik", href: "/admin/icerik", active: true },
  { label: "Kullanıcılar", href: "/admin/kullanicilar", active: true, adminOnly: true },
  { label: "Denetim", href: "/admin/denetim", active: true },
  { label: "Ayarlar", href: "/admin/ayarlar", active: true, adminOnly: true },
  { label: "Raporlar", href: "/admin/raporlar", active: true },
];

export function AdminShell({
  user,
  children,
}: {
  user: UserInfoDto;
  children: React.ReactNode;
}) {
  const pathname = usePathname();
  const [mobileOpen, setMobileOpen] = useState(false);

  const isCurrent = (href: string) => {
    const clean = pathname.replace(/^\/(tr|en)/, "") || "/";
    if (href === "/admin") return clean === "/admin";
    return clean === href || clean.startsWith(`${href}/`);
  };

  const isAdmin = user.roles.includes("Admin");
  const roleLabel = isAdmin ? "Admin" : "Staff";

  const sidebarContent = (
    <div className="flex flex-col h-full bg-primary text-text-on-primary">
      <div className="px-5 py-5 border-b border-white/15 flex items-center justify-between">
        <Link href="/admin" className="font-serif text-lg font-semibold tracking-wide">
          Toprak &amp; Sır
        </Link>
        <button
          type="button"
          onClick={() => setMobileOpen(false)}
          className="lg:hidden text-white/80 hover:text-white text-sm"
          aria-label="Menüyü kapat"
        >
          ✕
        </button>
      </div>
      <nav className="flex-1 overflow-y-auto px-3 py-4 space-y-1">
        {NAV_ITEMS.filter((item) => !item.adminOnly || isAdmin).map((item) => {
          if (!item.active || !item.href) {
            return (
              <div
                key={item.label}
                className="flex items-center justify-between px-3 py-2 rounded-md text-sm text-white/45 cursor-not-allowed"
                title="Yakında"
              >
                <span>{item.label}</span>
                <span className="text-[10px] uppercase tracking-wider bg-white/10 px-1.5 py-0.5 rounded">
                  Yakında
                </span>
              </div>
            );
          }

          const current = isCurrent(item.href);
          return (
            <Link
              key={item.label}
              href={item.href}
              onClick={() => setMobileOpen(false)}
              className={`block px-3 py-2 rounded-md text-sm transition-colors ${
                current
                  ? "bg-white/20 text-white font-medium"
                  : "text-white/85 hover:bg-white/10 hover:text-white"
              }`}
            >
              {item.label}
            </Link>
          );
        })}
      </nav>
      <div className="p-4 border-t border-white/15 text-xs text-white/75 space-y-1">
        <div className="font-medium text-white truncate">
          {user.firstName} {user.lastName}
        </div>
        <div className="flex items-center justify-between">
          <span>{roleLabel}</span>
          <Link href="/" className="underline hover:text-white">
            Vitrine Dön
          </Link>
        </div>
      </div>
    </div>
  );

  return (
    <ToastProvider>
      <div className="min-h-screen bg-background text-text font-sans flex">
        {/* Desktop sidebar */}
        <aside className="hidden lg:block w-60 shrink-0 border-r border-sage/30">
          <div className="sticky top-0 h-screen">{sidebarContent}</div>
        </aside>

        {/* Mobile drawer */}
        {mobileOpen && (
          <div className="fixed inset-0 z-40 lg:hidden flex">
            <div
              className="fixed inset-0 bg-black/40"
              onClick={() => setMobileOpen(false)}
            />
            <aside className="relative z-50 w-64 max-w-[80vw] h-full">{sidebarContent}</aside>
          </div>
        )}

        {/* Main area */}
        <div className="flex-1 min-w-0 flex flex-col">
          <header className="sticky top-0 z-20 border-b border-sage/30 bg-background/90 backdrop-blur px-4 sm:px-8 py-3.5 flex items-center justify-between gap-4">
            <div className="flex items-center gap-3">
              <button
                type="button"
                onClick={() => setMobileOpen(true)}
                className="lg:hidden rounded-md border border-sage/50 px-2.5 py-1.5 text-sm text-primary hover:bg-surface"
                aria-label="Menüyü aç"
              >
                ☰
              </button>
              <span className="font-serif text-lg text-primary font-semibold">
                Yönetim Paneli
              </span>
            </div>
            <div className="flex items-center gap-3 text-xs sm:text-sm">
              <Link
                href="/admin/stok"
                className="px-3 py-1.5 rounded-md border border-sage/50 bg-white/80 text-primary hover:bg-surface"
              >
                Stok Yönetimi
              </Link>
              <span className="hidden sm:inline-block px-2.5 py-1 rounded-full bg-surface text-primary font-medium">
                {roleLabel}
              </span>
            </div>
          </header>
          <main className="flex-1 p-4 sm:p-8 max-w-7xl w-full mx-auto">{children}</main>
        </div>
      </div>
    </ToastProvider>
  );
}
