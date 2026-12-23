"use client";

import React, { useEffect, useState } from "react";
import { Link } from "@/i18n/routing";
import { adminApi, type AdminDashboardDto } from "@/lib/admin-api";

function formatTry(amount: number) {
  return new Intl.NumberFormat("tr-TR", {
    style: "currency",
    currency: "TRY",
    maximumFractionDigits: 2,
  }).format(amount);
}

function formatDateTime(iso: string) {
  return new Intl.DateTimeFormat("tr-TR", {
    day: "2-digit",
    month: "short",
    hour: "2-digit",
    minute: "2-digit",
  }).format(new Date(iso));
}

export function AdminDashboardClient() {
  const [data, setData] = useState<AdminDashboardDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    adminApi
      .getDashboard()
      .then((res) => {
        if (active) setData(res);
      })
      .catch((err: unknown) => {
        if (active) setError(err instanceof Error ? err.message : "Panel verisi alınamadı.");
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  if (loading) {
    return <div className="text-sm text-text-muted py-12">Panel yükleniyor...</div>;
  }

  if (error || !data) {
    return (
      <div className="rounded-xl border border-accent/40 bg-white/80 p-6 text-sm text-accent-dark">
        {error ?? "Panel verisi yüklenemedi."}
      </div>
    );
  }

  const statCards = [
    {
      label: "Bugünkü Sipariş / Ciro",
      value: `${data.todayOrderCount} sipariş`,
      sub: formatTry(data.todayRevenue),
    },
    {
      label: "Haftalık Sipariş / Ciro",
      value: `${data.weekOrderCount} sipariş`,
      sub: formatTry(data.weekRevenue),
    },
    {
      label: "Bekleyen Ödemeler",
      value: String(data.pendingPaymentsCount),
      sub: "Onay/tahsilat bekliyor",
    },
    {
      label: "Onay Bekleyen İşler",
      value: `${data.pendingReviewsCount + data.pendingCustomOrdersCount + data.pendingBookingsCount}`,
      sub: `${data.pendingReviewsCount} yorum · ${data.pendingCustomOrdersCount} özel sipariş · ${data.pendingBookingsCount} randevu`,
    },
  ];

  return (
    <div className="space-y-8">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">Genel Bakış</h1>
          <p className="text-sm text-text-muted mt-1">
            Günlük satışlar, bekleyen işlemler, stok uyarıları ve yaklaşan seanslar.
          </p>
        </div>
        <div className="flex items-center gap-2">
          <Link
            href="/admin/urunler"
            className="px-4 py-2 rounded-md bg-primary text-text-on-primary text-sm font-medium hover:bg-primary-light"
          >
            Ürünleri Yönet
          </Link>
          <Link
            href="/admin/stok"
            className="px-4 py-2 rounded-md border border-sage/50 bg-white text-primary text-sm font-medium hover:bg-surface"
          >
            Stok Durumu
          </Link>
        </div>
      </div>

      {/* KPI Kartları */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        {statCards.map((c) => (
          <div
            key={c.label}
            className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-1.5"
          >
            <div className="text-xs uppercase tracking-wide text-text-muted">{c.label}</div>
            <div className="font-serif text-2xl text-primary">{c.value}</div>
            <div className="text-xs text-text-muted">{c.sub}</div>
          </div>
        ))}
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        {/* Düşük Stok Uyarıları */}
        <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="font-serif text-xl text-primary">
              Düşük Stok Uyarıları ({data.lowStockCount})
            </h2>
            <Link href="/admin/stok" className="text-xs text-secondary underline hover:text-primary">
              Tümünü Gör
            </Link>
          </div>
          {data.lowStockItems.length === 0 ? (
            <p className="text-sm text-text-muted">
              Eşik altında ({data.lowStockThreshold} ve daha az) ürün bulunmuyor.
            </p>
          ) : (
            <ul className="divide-y divide-sage/20 text-sm">
              {data.lowStockItems.map((item) => (
                <li
                  key={`${item.productId}-${item.productVariantId ?? "base"}`}
                  className="py-2.5 flex items-center justify-between gap-3"
                >
                  <div className="min-w-0">
                    <Link
                      href={`/admin/urunler/${item.productId}`}
                      className="font-medium text-text hover:text-primary truncate block"
                    >
                      {item.productName}
                    </Link>
                    {(item.variantLabel || item.sku) && (
                      <div className="text-xs text-text-muted">
                        {[item.variantLabel, item.sku].filter(Boolean).join(" · ")}
                      </div>
                    )}
                  </div>
                  <span className="shrink-0 px-2.5 py-0.5 rounded-full text-xs font-medium bg-accent/15 text-accent-dark">
                    Mevcut: {item.availableQuantity} (Rezerve: {item.quantityReserved})
                  </span>
                </li>
              ))}
            </ul>
          )}
        </section>

        {/* Yaklaşan 7 Günün Seansları */}
        <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-4">
          <h2 className="font-serif text-xl text-primary">Yaklaşan 7 Günün Seansları</h2>
          {data.upcomingSessions.length === 0 ? (
            <p className="text-sm text-text-muted">Önümüzdeki 7 gün için planlı seans yok.</p>
          ) : (
            <ul className="divide-y divide-sage/20 text-sm">
              {data.upcomingSessions.map((s) => (
                <li key={s.sessionId} className="py-2.5 flex items-center justify-between gap-3">
                  <div className="min-w-0">
                    <div className="font-medium text-text truncate">{s.serviceTitle}</div>
                    <div className="text-xs text-text-muted">
                      {formatDateTime(s.startsAt)}
                      {s.locationName ? ` · ${s.locationName}` : ""}
                    </div>
                  </div>
                  <span className="shrink-0 px-2.5 py-0.5 rounded-full text-xs font-medium bg-surface text-primary">
                    {s.bookedCount} / {s.capacity}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </div>
  );
}
