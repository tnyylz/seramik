"use client";

import React, { useCallback, useEffect, useState } from "react";
import {
  adminApi,
  type AdminPaymentEventDto,
  type AdminPaymentListItemDto,
} from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { useToast } from "./ToastProvider";

function formatTry(val: number) {
  return new Intl.NumberFormat("tr-TR", {
    style: "currency",
    currency: "TRY",
    maximumFractionDigits: 2,
  }).format(val);
}

export function PaymentsClient({ isAdmin }: { isAdmin: boolean }) {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminPaymentListItemDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState("");
  const [loading, setLoading] = useState(true);

  const [eventsModalPayment, setEventsModalPayment] = useState<AdminPaymentListItemDto | null>(null);
  const [events, setEvents] = useState<AdminPaymentEventDto[]>([]);
  const [loadingEvents, setLoadingEvents] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getPayments({ status, search, page, pageSize });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Ödemeler yüklenemedi.", "error");
    } finally {
      setLoading(false);
    }
  }, [status, search, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const openEvents = async (payment: AdminPaymentListItemDto) => {
    setEventsModalPayment(payment);
    setLoadingEvents(true);
    try {
      const res = await adminApi.getPaymentEvents(payment.id);
      setEvents(res);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Ödeme olayları alınamadı.", "error");
    } finally {
      setLoadingEvents(false);
    }
  };

  const columns: Column<AdminPaymentListItemDto>[] = [
    {
      key: "ref",
      header: "Referans",
      render: (p) => (
        <div>
          <div className="font-medium text-primary">
            {p.orderNumber ? `Sipariş: ${p.orderNumber}` : p.bookingReferenceCode ? `Randevu: ${p.bookingReferenceCode}` : "-"}
          </div>
          <div className="text-xs text-text-muted font-mono">{p.conversationId}</div>
        </div>
      ),
    },
    {
      key: "iyzico",
      header: "iyzico ID",
      render: (p) => <span className="font-mono text-xs">{p.iyzicoPaymentId ?? "-"}</span>,
    },
    {
      key: "amount",
      header: "Tutar",
      render: (p) => <span className="font-medium">{formatTry(p.amount)}</span>,
    },
    {
      key: "status",
      header: "Durum",
      render: (p) => (
        <span className="px-2.5 py-0.5 rounded-full text-xs font-medium bg-surface text-primary">
          {String(p.status)}
        </span>
      ),
    },
    {
      key: "date",
      header: "Tarih",
      render: (p) => (
        <span className="text-xs text-text-muted">
          {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short", timeStyle: "short" }).format(
            new Date(p.paidAt ?? p.createdAt)
          )}
        </span>
      ),
    },
    ...(isAdmin
      ? [
          {
            key: "events",
            header: "Ham Kayıt",
            className: "text-right",
            render: (p: AdminPaymentListItemDto) => (
              <button
                type="button"
                onClick={() => openEvents(p)}
                className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
              >
                Olaylar
              </button>
            ),
          },
        ]
      : []),
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl text-primary">Ödemeler</h1>
        <p className="text-sm text-text-muted mt-1">
          Salt okunur ödeme listesi.{isAdmin ? " Ham PaymentEvent kayıtlarını inceleyebilirsiniz." : ""}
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
        searchPlaceholder="iyzico ID veya ConversationId ara..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
        onPageChange={setPage}
        rowKey={(p) => p.id}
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
            <option value="Pending">Pending</option>
            <option value="Authorized">Authorized</option>
            <option value="Paid">Paid</option>
            <option value="Failed">Failed</option>
            <option value="Refunded">Refunded</option>
            <option value="PartiallyRefunded">PartiallyRefunded</option>
          </select>
        }
      />

      {eventsModalPayment && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-2xl rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4 max-h-[85vh] flex flex-col">
            <div className="flex items-center justify-between">
              <h3 className="font-serif text-xl text-primary">
                PaymentEvent Kayıtları ({eventsModalPayment.iyzicoPaymentId ?? eventsModalPayment.conversationId})
              </h3>
              <button
                type="button"
                onClick={() => setEventsModalPayment(null)}
                className="text-sm text-text-muted hover:text-text"
              >
                ✕
              </button>
            </div>
            <div className="overflow-y-auto space-y-3 flex-1">
              {loadingEvents ? (
                <div className="text-sm text-text-muted">Yükleniyor...</div>
              ) : events.length === 0 ? (
                <div className="text-sm text-text-muted">Kayıt bulunamadı.</div>
              ) : (
                events.map((ev) => (
                  <div key={ev.id} className="rounded-lg border border-sage/30 bg-white p-3 space-y-1.5 text-xs">
                    <div className="flex items-center justify-between font-medium text-primary">
                      <span>{ev.eventType}</span>
                      <span className="text-text-muted">
                        {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short", timeStyle: "medium" }).format(
                          new Date(ev.receivedAt)
                        )}
                      </span>
                    </div>
                    <pre className="bg-surface/40 p-2 rounded overflow-x-auto text-[11px] max-h-40">
                      {ev.rawPayload}
                    </pre>
                  </div>
                ))
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
