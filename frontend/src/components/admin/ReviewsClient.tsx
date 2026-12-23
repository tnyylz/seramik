"use client";

import React, { useCallback, useEffect, useState } from "react";
import { adminApi, type AdminReviewDto } from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { ConfirmDialog } from "./ConfirmDialog";
import { Field, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

export function ReviewsClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminReviewDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [status, setStatus] = useState("Pending");
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);

  const [rejectTarget, setRejectTarget] = useState<AdminReviewDto | null>(null);
  const [rejectReason, setRejectReason] = useState("");
  const [deleteTarget, setDeleteTarget] = useState<AdminReviewDto | null>(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getReviews({ status, search, page, pageSize });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Yorumlar alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [status, search, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const handleApprove = async (id: string) => {
    try {
      await adminApi.approveReview(id);
      notify("Yorum onaylandı.", "success");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Onaylanamadı.", "error");
    }
  };

  const handleReject = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!rejectTarget) return;
    setBusy(true);
    try {
      await adminApi.rejectReview(rejectTarget.id, rejectReason.trim() || undefined);
      notify("Yorum reddedildi.", "success");
      setRejectTarget(null);
      setRejectReason("");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Reddedilemedi.", "error");
    } finally {
      setBusy(false);
    }
  };

  const handleDelete = async () => {
    if (!deleteTarget) return;
    setBusy(true);
    try {
      await adminApi.deleteReview(deleteTarget.id);
      notify("Yorum silindi.", "success");
      setDeleteTarget(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Silinemedi.", "error");
    } finally {
      setBusy(false);
    }
  };

  const columns: Column<AdminReviewDto>[] = [
    {
      key: "product",
      header: "Ürün / Yazar",
      render: (r) => (
        <div>
          <div className="font-medium text-primary">{r.productNameTr}</div>
          <div className="text-xs text-text-muted">
            {r.displayName} · {"★".repeat(r.rating)}
          </div>
        </div>
      ),
    },
    {
      key: "body",
      header: "Yorum",
      render: (r) => (
        <div className="max-w-md text-xs">
          {r.title && <div className="font-medium text-text">{r.title}</div>}
          <div className="text-text-muted line-clamp-2">{r.body}</div>
        </div>
      ),
    },
    {
      key: "status",
      header: "Durum",
      render: (r) => (
        <span className="px-2 py-0.5 rounded-full text-xs font-medium bg-surface text-primary">
          {String(r.status)}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (r) => (
        <div className="flex items-center justify-end gap-2">
          {String(r.status) !== "Approved" && (
            <button
              type="button"
              onClick={() => handleApprove(r.id)}
              className="px-2.5 py-1 rounded bg-primary text-white text-xs"
            >
              Onayla
            </button>
          )}
          {String(r.status) !== "Rejected" && (
            <button
              type="button"
              onClick={() => {
                setRejectTarget(r);
                setRejectReason("");
              }}
              className="px-2.5 py-1 rounded border border-sage/50 text-xs text-text"
            >
              Reddet
            </button>
          )}
          <button
            type="button"
            onClick={() => setDeleteTarget(r)}
            className="px-2.5 py-1 rounded border border-accent/40 text-xs text-accent-dark"
          >
            Sil
          </button>
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl text-primary">Yorum Onay Kuyruğu</h1>
        <p className="text-sm text-text-muted mt-1">
          Yalnızca onaylanan yorumlar ürün sayfalarında yayınlanır.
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
        searchPlaceholder="Yorum veya yazar ara..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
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
            <option value="">Tümü</option>
            <option value="Pending">Pending (Bekleyen)</option>
            <option value="Approved">Approved (Onaylı)</option>
            <option value="Rejected">Rejected (Reddedilen)</option>
          </select>
        }
      />

      {rejectTarget && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleReject}
            className="w-full max-w-md rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4"
          >
            <h3 className="font-serif text-xl text-primary">Yorumu Reddet</h3>
            <Field label="Ret Nedeni">
              <TextInput value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} />
            </Field>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setRejectTarget(null)}
                className="px-4 py-2 rounded-md border border-sage/50 text-sm"
              >
                Vazgeç
              </button>
              <button
                type="submit"
                disabled={busy}
                className="px-4 py-2 rounded-md bg-accent-dark text-white text-sm"
              >
                Reddet
              </button>
            </div>
          </form>
        </div>
      )}

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title="Yorumu Sil"
        description="Bu yorum silinecektir. Onaylıyor musunuz?"
        confirmLabel="Evet, Sil"
        busy={busy}
        onConfirm={handleDelete}
        onCancel={() => setDeleteTarget(null)}
      />
    </div>
  );
}
