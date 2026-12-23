"use client";

import React, { useCallback, useEffect, useState } from "react";
import { useLocale } from "next-intl";
import { useQueryClient } from "@tanstack/react-query";
import { Link } from "@/i18n/routing";
import { formatPrice, type ProductListItemDto } from "@/lib/catalog-api";
import { cartApi } from "@/lib/commerce-api";
import { ApiError } from "@/lib/auth-api";

async function getCsrf(): Promise<string> {
  const res = await fetch("/api/v1/auth/csrf", { credentials: "include", cache: "no-store" });
  const data = (await res.json()) as { token: string };
  return data.token;
}

export function FavoritesClient({ emptyLabel }: { emptyLabel: string }) {
  const locale = useLocale();
  const queryClient = useQueryClient();
  const [items, setItems] = useState<ProductListItemDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [addingId, setAddingId] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [noticeFading, setNoticeFading] = useState(false);

  useEffect(() => {
    if (!notice) {
      setNoticeFading(false);
      return;
    }
    setNoticeFading(false);
    const fadeTimer = setTimeout(() => setNoticeFading(true), 1000);
    const clearTimer = setTimeout(() => {
      setNotice(null);
      setNoticeFading(false);
    }, 1500);
    return () => {
      clearTimeout(fadeTimer);
      clearTimeout(clearTimer);
    };
  }, [notice]);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await fetch(`/api/v1/favorites?locale=${locale}`, {
        credentials: "include",
        cache: "no-store",
      });
      if (res.ok) setItems(await res.json());
    } finally {
      setLoading(false);
    }
  }, [locale]);

  useEffect(() => {
    load();
  }, [load]);

  const handleRemove = async (productId: string) => {
    const csrf = await getCsrf();
    await fetch(`/api/v1/favorites/${productId}`, {
      method: "DELETE",
      credentials: "include",
      headers: { "X-XSRF-TOKEN": csrf },
    });
    setItems((prev) => prev.filter((p) => p.id !== productId));
    setNotice(locale === "en" ? "Removed from favorites." : "Favorilerden çıkarıldı.");
  };

  const handleAddToCart = async (productId: string) => {
    setAddingId(productId);
    try {
      await cartApi.addItem({ productId, quantity: 1 }, locale);
      await queryClient.invalidateQueries({ queryKey: ["cart"] });
      setNotice(locale === "en" ? "Added to cart." : "Sepete eklendi.");
    } catch (err) {
      setNotice(
        err instanceof ApiError
          ? err.message
          : locale === "en"
            ? "Could not add to cart."
            : "Sepete eklenemedi."
      );
    } finally {
      setAddingId(null);
    }
  };

  if (loading) {
    return <div className="text-sm text-text-muted py-10 text-center">Yükleniyor...</div>;
  }

  if (items.length === 0) {
    return (
      <div className="bg-white/70 border border-sage/30 rounded-xl p-10 text-center text-text-muted font-sans">
        {emptyLabel}
      </div>
    );
  }

  return (
    <div className="space-y-4">
      {notice && (
        <div
          className={`rounded-lg border border-sage/40 bg-sage/15 px-4 py-2.5 text-xs text-primary font-medium transition-opacity duration-500 ${
            noticeFading ? "opacity-0" : "opacity-100"
          }`}
        >
          {notice}
        </div>
      )}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-6">
      {items.map((p) => (
        <div key={p.id} className="rounded-xl border border-sage/30 bg-white/85 overflow-hidden shadow-sm flex flex-col">
          <Link href={`/urunler/${p.slug}`} className="block">
            {p.primaryImage ? (
              // eslint-disable-next-line @next/next/no-img-element
              <img src={p.primaryImage.url400} alt={p.name} className="h-56 w-full object-cover" />
            ) : (
              <div className="h-56 w-full bg-surface flex items-center justify-center text-text-muted text-xs">
                Görsel yok
              </div>
            )}
          </Link>
          <div className="p-4 flex-1 flex flex-col justify-between space-y-3">
            <div>
              <Link href={`/urunler/${p.slug}`} className="font-serif text-lg text-primary hover:underline block">
                {p.name}
              </Link>
              <div className="text-sm font-medium text-text mt-1">{formatPrice(p.basePrice, locale)}</div>
            </div>
            <div className="flex items-center gap-2 pt-1">
              <button
                type="button"
                onClick={() => handleAddToCart(p.id)}
                disabled={addingId === p.id || (p.availableStock <= 0 && !p.preOrderEnabled)}
                className="flex-1 py-2 px-3 rounded-lg bg-primary text-white text-xs font-medium hover:bg-primary/90 disabled:opacity-50 transition-colors"
              >
                {p.availableStock <= 0 && !p.preOrderEnabled
                  ? locale === "en"
                    ? "Out of Stock"
                    : "Tükendi"
                  : addingId === p.id
                    ? locale === "en"
                      ? "Adding..."
                      : "Ekleniyor..."
                    : locale === "en"
                      ? "Add to Cart"
                      : "Sepete Ekle"}
              </button>
              <button
                type="button"
                onClick={() => handleRemove(p.id)}
                aria-label={locale === "en" ? "Remove from Favorites" : "Favorilerden Çıkar"}
                title={locale === "en" ? "Remove from Favorites" : "Favorilerden Çıkar"}
                className="p-2 rounded-lg border border-accent/40 text-accent-dark hover:bg-accent/10 transition-colors"
              >
                <svg
                  xmlns="http://www.w3.org/2000/svg"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="1.75"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  className="w-4 h-4"
                >
                  <path d="M3 6h18" />
                  <path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />
                  <path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6" />
                  <path d="M10 11v6" />
                  <path d="M14 11v6" />
                </svg>
              </button>
            </div>
          </div>
        </div>
      ))}
      </div>
    </div>
  );
}
