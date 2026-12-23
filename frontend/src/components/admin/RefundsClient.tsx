"use client";

import React, { useCallback, useEffect, useState } from "react";
import { adminApi, type AdminRefundListItemDto } from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { ConfirmDialog } from "./ConfirmDialog";
import { useToast } from "./ToastProvider";

function formatTry(val: number) {
  return new Intl.NumberFormat("tr-TR", {
    style: "currency",
    currency: "TRY",
    maximumFractionDigits: 2,
  }).format(val);
}

export function RefundsClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminRefundListItemDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [status, setStatus] = useState("Requested");
  const [loading, setLoading] = useState(true);

  const [approveTarget, setApproveTarget] = useState<AdminRefundListItemDto | null>(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getRefunds({ status, page, pageSize });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "İade listesi alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [status, page, notify]);

  useEffect(() => {
    load();
  }, [load]);

  const handleApprove = async () => {
    if (!approveTarget) return;
    setBusy(true);
    try {
      await adminApi.approveRefund(approveTarget.id);
      notify("İade iyzico üzerinden onaylandı ve müşteriye e-posta gönderildi.", "success");
      setApproveTarget(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "İade onaylanamadı.", "error");
    } finally {
      setBusy(false);
    }
  };

  const columns: Column<AdminRefundListItemDto>[] = [
    {
      key: "ref",
      header: "Kaynak / Referans",
      render: (r) => (
        <div>
          <div className="font-medium text-primary">
            {r.targetType}: {r.referenceNumber ?? "-"}
          </div>
          <div className="text-xs text-text-muted">{r.customerEmail ?? "-"}</div>
        </div>
      ),
    },
    {
      key: "amount",
      header: "İade / Ödeme",
      render: (r) => (
        <div>
          <div className="font-medium">{formatTry(r.refundAmount)}</div>
          <div className="text-xs text-text-muted">Ödeme: {formatTry(r.paymentAmount)}</div>
        </div>
      ),
    },
    {
      key: "reason",
      header: "Neden",
      render: (r) => <span className="text-xs text-text-muted">{r.reason ?? "-"}</span>,
    },
    {
      key: "status",
      header: "Durum",
      render: (r) => (
        <span className="px-2.5 py-0.5 rounded-full text-xs font-medium bg-surface text-primary">
          {String(r.status)}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (r) =>
        r.status === "Requested" || r.status === "Pending" || r.status === 0 || r.status === 1 ? (
          <button
            type="button"
            onClick={() => setApproveTarget(r)}
            className="px-3 py-1 rounded bg-accent text-white text-xs font-medium hover:bg-accent-dark"
          >
            İadeyi Onayla
          </button>
        ) : (
          <span className="text-xs text-text-muted">{r.iyzicoRefundReference ?? "—"}</span>
        ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl text-primary">İade Talepleri</h1>
        <p className="text-sm text-text-muted mt-1">
          Sipariş ve randevu iptallerinden gelen iade taleplerini iyzico üzerinden onaylayın (Yalnızca Admin).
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
        rowKey={(r) => r.id}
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
            <option value="Requested">Requested (Bekleyen)</option>
            <option value="Success">Success (Tamamlanan)</option>
            <option value="Failed">Failed (Başarısız)</option>
          </select>
        }
      />

      <ConfirmDialog
        open={Boolean(approveTarget)}
        title="Para İadesini Onayla"
        description={`${approveTarget?.referenceNumber ?? ""} için ${
          approveTarget ? formatTry(approveTarget.refundAmount) : ""
        } tutarında iyzico iadesi başlatılacaktır. Onaylıyor musunuz?`}
        confirmLabel="Evet, İade Et"
        danger={false}
        busy={busy}
        onConfirm={handleApprove}
        onCancel={() => setApproveTarget(null)}
      />
    </div>
  );
}
