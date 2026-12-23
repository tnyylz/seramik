"use client";

import React from "react";
import { usePathname } from "next/navigation";
import { Link } from "@/i18n/routing";

const ACCOUNT_NAV = [
  { href: "/hesabim", labelTr: "Profil & Güvenlik", labelEn: "Profile & Security" },
  { href: "/siparislerim", labelTr: "Siparişlerim", labelEn: "My Orders" },
  { href: "/adreslerim", labelTr: "Adreslerim", labelEn: "My Addresses" },
  { href: "/favoriler", labelTr: "Favorilerim", labelEn: "Favorites" },
  { href: "/hesabim/randevularim", labelTr: "Randevularım", labelEn: "My Bookings" },
  { href: "/hesabim/ozel-siparisler", labelTr: "Özel Siparişlerim", labelEn: "Custom Orders" },
];

export function AccountShell({
  locale,
  title,
  subtitle,
  children,
}: {
  locale: string;
  title: string;
  subtitle?: string;
  children: React.ReactNode;
}) {
  const pathname = usePathname();
  const clean = pathname.replace(/^\/(tr|en)/, "") || "/";

  return (
    <div className="max-w-6xl mx-auto w-full px-4 sm:px-6 lg:px-8 py-10">
      <div className="mb-8 border-b border-sage/30 pb-5">
        <h1 className="font-serif text-3xl sm:text-4xl text-primary">{title}</h1>
        {subtitle && <p className="text-sm text-text-muted mt-1">{subtitle}</p>}
      </div>

      {/* Mobile horizontal tabs */}
      <nav className="lg:hidden flex gap-2 overflow-x-auto pb-4 mb-6 border-b border-sage/20">
        {ACCOUNT_NAV.map((item) => {
          const active = clean === item.href;
          return (
            <Link
              key={item.href}
              href={item.href}
              className={`shrink-0 px-3.5 py-2 rounded-full text-xs font-medium transition-colors ${
                active
                  ? "bg-primary text-white"
                  : "bg-white/80 border border-sage/40 text-text hover:bg-surface"
              }`}
            >
              {locale === "en" ? item.labelEn : item.labelTr}
            </Link>
          );
        })}
      </nav>

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-8 items-start">
        {/* Desktop sidebar */}
        <aside className="hidden lg:block lg:col-span-3 rounded-2xl border border-sage/30 bg-white/85 p-3 shadow-sm space-y-1">
          {ACCOUNT_NAV.map((item) => {
            const active = clean === item.href;
            return (
              <Link
                key={item.href}
                href={item.href}
                className={`block px-4 py-2.5 rounded-xl text-sm transition-colors ${
                  active
                    ? "bg-primary text-white font-medium shadow-xs"
                    : "text-text hover:bg-surface/60 hover:text-primary"
                }`}
              >
                {locale === "en" ? item.labelEn : item.labelTr}
              </Link>
            );
          })}
        </aside>

        {/* Main content */}
        <div className="lg:col-span-9 min-w-0">{children}</div>
      </div>
    </div>
  );
}
