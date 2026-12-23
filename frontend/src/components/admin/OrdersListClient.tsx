"use client";

import React, { useCallback, useEffect, useState } from "react";
import { Link } from "@/i18n/routing";
import { adminApi, type AdminOrderListItemDto } from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { useToast } from "./ToastProvider";

const ORDER_STATUS_LABELS: Record<string, string> = {
  PendingPayment: "Ödeme Bekliyor",
  PaymentFailed: "Ödeme Başarısız",
  Processing: "Hazırlanıyor",
  InProduction: "Üretimde",
  Shipped: "Kargoya Verildi",
  Delivered: "Teslim Edildi",
  Cancelled: "İptal Edildi",
  Refunded: "İade Edildi",
};

function formatTry(val: number) {
  return new Intl.NumberFormat("tr-TR", {
    style: "currency",
    currency: "TRY",
    maximumFractionDigits: 2,
  }).format(val);
}

export function OrdersListClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminOrderListItemDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getOrders({
        status,
        from: from ? new Date(from).toISOString() : undefined,
        to: to ? new Date(`${to}T23:59:59`).toISOString() : undefined,
        search,
        page,
        pageSize,
      });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Siparişler yüklenemedi.", "error");
    } finally {
      setLoading(false);
    }
  }, [status, from, to, search, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const columns: Column<AdminOrderListItemDto>[] = [
    {
      key: "orderNumber",
      header: "Sipariş No",
      render: (o) => (
        <Link href={`/admin/siparisler/${o.id}`} className="font-medium text-primary hover:underline">
          {o.orderNumber}
        </Link>
      ),
    },
    {
      key: "customer",
      header: "Müşteri",
      render: (o) => (
        <div>
          <div className="font-medium text-text">{o.customerName}</div>
          <div className="text-xs text-text-muted">{o.contactEmail}</div>
        </div>
      ),
    },
    {
      key: "status",
      header: "Durum",
      render: (o) => (
        <span className="px-2.5 py-0.5 rounded-full text-xs font-medium bg-surface text-primary">
          {ORDER_STATUS_LABELS[String(o.status)] ?? String(o.status)}
        </span>
      ),
    },
    {
      key: "total",
      header: "Tutar",
      render: (o) => <span className="font-medium">{formatTry(o.totalAmount)}</span>,
    },
    {
      key: "date",
      header: "Tarih",
      render: (o) => (
        <span className="text-xs text-text-muted">
          {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short", timeStyle: "short" }).format(
            new Date(o.createdAt)
          )}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (o) => (
        <Link
          href={`/admin/siparisler/${o.id}`}
          className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
        >
          Detay
        </Link>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl text-primary">Siparişler</h1>
        <p className="text-sm text-text-muted mt-1">
          Sipariş durumlarını yönetin, kargo bilgisi girin ve iç not ekleyin.
        </p>
      </div>

      <DataTable
        columns={columns}
        items={items}
        totalCount={totalCount}
        page={page}
        pageSize={pageSize}
        loading={loading}
        search={search}
        searchPlaceholder="Sipariş no, e-posta veya müşteri adı..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
        onPageChange={setPage}
        rowKey={(o) => o.id}
        filters={
          <>
            <select
              value={status}
              onChange={(e) => {
                setStatus(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
            >
              <option value="">Tüm Durumlar</option>
              {Object.entries(ORDER_STATUS_LABELS).map(([k, v]) => (
                <option key={k} value={k}>
                  {v}
                </option>
              ))}
            </select>
            <input
              type="date"
              value={from}
              onChange={(e) => {
                setFrom(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
              aria-label="Başlangıç tarihi"
            />
            <input
              type="date"
              value={to}
              onChange={(e) => {
                setTo(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
              aria-label="Bitiş tarihi"
            />
          </>
        }
      />
    </div>
  );
}
