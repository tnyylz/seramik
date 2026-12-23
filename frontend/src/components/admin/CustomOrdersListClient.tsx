"use client";

import React, { useCallback, useEffect, useState } from "react";
import { Link } from "@/i18n/routing";
import { adminApi, type AdminCustomOrderSummaryDto } from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { useToast } from "./ToastProvider";

const STATUS_OPTIONS = [
  "PendingReview",
  "UnderReview",
  "QuoteSent",
  "QuoteApproved",
  "QuoteRejected",
  "Paid",
  "InProduction",
  "ReadyToShip",
  "Shipped",
  "Completed",
  "Cancelled",
];

export function CustomOrdersListClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminCustomOrderSummaryDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [status, setStatus] = useState("");
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getCustomOrders({ status, page, pageSize });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Özel siparişler yüklenemedi.", "error");
    } finally {
      setLoading(false);
    }
  }, [status, page, notify]);

  useEffect(() => {
    load();
  }, [load]);

  const columns: Column<AdminCustomOrderSummaryDto>[] = [
    {
      key: "requestNumber",
      header: "Talep No",
      render: (c) => (
        <Link href={`/admin/ozel-siparisler/${c.id}`} className="font-medium text-primary hover:underline">
          {c.requestNumber}
        </Link>
      ),
    },
    {
      key: "desc",
      header: "Açıklama",
      render: (c) => <span className="text-xs text-text-muted line-clamp-2 max-w-md">{c.descriptionPreview}</span>,
    },
    {
      key: "status",
      header: "Durum",
      render: (c) => (
        <span className="px-2.5 py-0.5 rounded-full text-xs font-medium bg-surface text-primary">
          {String(c.status)}
        </span>
      ),
    },
    {
      key: "counts",
      header: "Ek / Teklif",
      render: (c) => (
        <span className="text-xs text-text-muted">
          {c.attachmentCount} ek · {c.quoteCount} teklif
        </span>
      ),
    },
    {
      key: "date",
      header: "Tarih",
      render: (c) => (
        <span className="text-xs text-text-muted">
          {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short" }).format(new Date(c.createdAt))}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (c) => (
        <Link
          href={`/admin/ozel-siparisler/${c.id}`}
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
        <h1 className="font-serif text-3xl text-primary">Özel Siparişler</h1>
        <p className="text-sm text-text-muted mt-1">
          Özel üretim taleplerini inceleyin, teklif hazırlayın/revize edin ve durumu yönetin.
        </p>
      </div>

      <DataTable
        columns={columns}
        items={items}
        totalCount={totalCount}
        page={page}
        pageSize={pageSize}
        loading={loading}
        onPageChange={setPage}
        rowKey={(c) => c.id}
        filters={
          <select
            value={status}
            onChange={(e) => {
              setStatus(e.target.value);
              setPage(1);
            }}
            className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
          >
            <option value="">Tüm Durumlar</option>
            {STATUS_OPTIONS.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        }
      />
    </div>
  );
}
