"use client";

import React, { useCallback, useEffect, useState } from "react";
import { adminApi, type SalesReportDto } from "@/lib/admin-api";
import { useToast } from "./ToastProvider";

function formatTry(val: number) {
  return new Intl.NumberFormat("tr-TR", {
    style: "currency",
    currency: "TRY",
    maximumFractionDigits: 2,
  }).format(val);
}

export function ReportsClient() {
  const { notify } = useToast();
  const [from, setFrom] = useState(() => {
    const d = new Date();
    d.setDate(d.getDate() - 30);
    return d.toISOString().slice(0, 10);
  });
  const [to, setTo] = useState(() => new Date().toISOString().slice(0, 10));
  const [report, setReport] = useState<SalesReportDto | null>(null);
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getSalesReport({
        from: from ? new Date(from).toISOString() : undefined,
        to: to ? new Date(`${to}T23:59:59`).toISOString() : undefined,
      });
      setReport(res);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Rapor alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [from, to, notify]);

  useEffect(() => {
    load();
  }, [load]);

  const csvUrl = `/api/v1/admin/reports/sales/csv?from=${encodeURIComponent(
    new Date(from).toISOString()
  )}&to=${encodeURIComponent(new Date(`${to}T23:59:59`).toISOString())}`;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">Raporlar</h1>
          <p className="text-sm text-text-muted mt-1">
            Tarih aralığına göre satış, ödeme dağılımı, randevu doluluğu ve CSV dışa aktarım.
          </p>
        </div>
        <a
          href={csvUrl}
          className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark"
        >
          CSV İndir
        </a>
      </div>

      <div className="flex flex-wrap items-center gap-3 bg-white/85 border border-sage/30 rounded-xl p-3">
        <input
          type="date"
          value={from}
          onChange={(e) => setFrom(e.target.value)}
          className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
        />
        <input
          type="date"
          value={to}
          onChange={(e) => setTo(e.target.value)}
          className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
        />
      </div>

      {loading || !report ? (
        <div className="text-sm text-text-muted py-12">Rapor hazırlanıyor...</div>
      ) : (
        <div className="space-y-6">
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
            <div className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm">
              <div className="text-xs text-text-muted uppercase">Toplam Ciro</div>
              <div className="font-serif text-2xl text-primary mt-1">{formatTry(report.totalRevenue)}</div>
            </div>
            <div className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm">
              <div className="text-xs text-text-muted uppercase">Sipariş Sayısı</div>
              <div className="font-serif text-2xl text-primary mt-1">{report.orderCount}</div>
            </div>
            <div className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm">
              <div className="text-xs text-text-muted uppercase">Randevu Doluluk Oranı</div>
              <div className="font-serif text-2xl text-primary mt-1">%{report.bookingOccupancyRate}</div>
              <div className="text-xs text-text-muted">
                {report.totalSessionBooked} / {report.totalSessionCapacity} kontenjan
              </div>
            </div>
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
            <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
              <h2 className="font-serif text-xl text-primary">En Çok Satan Ürünler</h2>
              {report.topProducts.length === 0 ? (
                <p className="text-xs text-text-muted">Veri yok.</p>
              ) : (
                <ul className="divide-y divide-sage/20 text-sm">
                  {report.topProducts.map((p, idx) => (
                    <li key={`${p.productId ?? idx}`} className="py-2 flex items-center justify-between">
                      <span>{p.productName}</span>
                      <span className="text-xs text-text-muted">
                        {p.quantitySold} adet · {formatTry(p.revenue)}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </section>

            <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
              <h2 className="font-serif text-xl text-primary">Ödeme Durumu Dağılımı</h2>
              {report.paymentStatusBreakdown.length === 0 ? (
                <p className="text-xs text-text-muted">Veri yok.</p>
              ) : (
                <ul className="divide-y divide-sage/20 text-sm">
                  {report.paymentStatusBreakdown.map((b) => (
                    <li key={b.status} className="py-2 flex items-center justify-between">
                      <span>{b.status}</span>
                      <span className="text-xs text-text-muted">
                        {b.count} işlem · {formatTry(b.amount)}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </section>
          </div>
        </div>
      )}
    </div>
  );
}
