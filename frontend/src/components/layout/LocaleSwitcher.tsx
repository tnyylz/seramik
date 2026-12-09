"use client";

import { usePathname, Link } from "@/i18n/routing";

export function LocaleSwitcher({ currentLocale }: { currentLocale: string }) {
  const pathname = usePathname();

  return (
    <div className="flex items-center rounded-md border border-sage/40 text-xs font-sans overflow-hidden">
      <Link
        href={pathname}
        locale="tr"
        className={`px-2 py-1 transition-colors ${
          currentLocale === "tr"
            ? "bg-primary text-text-on-primary font-medium"
            : "text-text-muted hover:bg-surface"
        }`}
      >
        TR
      </Link>
      <Link
        href={pathname}
        locale="en"
        className={`px-2 py-1 transition-colors ${
          currentLocale === "en"
            ? "bg-primary text-text-on-primary font-medium"
            : "text-text-muted hover:bg-surface"
        }`}
      >
        EN
      </Link>
    </div>
  );
}
