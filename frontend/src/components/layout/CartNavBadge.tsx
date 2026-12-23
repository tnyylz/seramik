"use client";

import { useQuery } from "@tanstack/react-query";
import { useLocale } from "next-intl";
import { Link } from "@/i18n/routing";
import { cartApi } from "@/lib/commerce-api";

export function CartNavBadge({ label }: { label: string }) {
  const locale = useLocale();
  const { data } = useQuery({
    queryKey: ["cart", locale],
    queryFn: () => cartApi.get(locale),
  });

  const count = data?.items.reduce((sum, i) => sum + i.quantity, 0) ?? 0;

  return (
    <Link
      href="/sepet"
      aria-label={label}
      title={label}
      className="relative p-2 rounded-full text-text hover:bg-surface hover:text-primary transition-colors"
    >
      <svg
        className="w-5 h-5"
        fill="none"
        stroke="currentColor"
        strokeWidth={1.6}
        viewBox="0 0 24 24"
        aria-hidden="true"
      >
        <path
          strokeLinecap="round"
          strokeLinejoin="round"
          d="M15.75 10.5V6a3.75 3.75 0 10-7.5 0v4.5m11.356-1.993l1.263 12c.07.665-.45 1.243-1.119 1.243H4.25a1.125 1.125 0 01-1.12-1.243l1.264-12A1.125 1.125 0 015.513 7.5h12.974c.576 0 1.059.435 1.119 1.007z"
        />
      </svg>
      {count > 0 && (
        <span className="absolute -top-0.5 -right-0.5 min-w-4 h-4 px-1 rounded-full bg-accent text-white text-[10px] font-sans font-semibold flex items-center justify-center">
          {count}
        </span>
      )}
    </Link>
  );
}
