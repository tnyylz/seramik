"use client";

import React, { useCallback, useEffect, useState } from "react";
import { adminApi, type AdminAuditLogDto } from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { useToast } from "./ToastProvider";

export function AuditClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminAuditLogDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 25;
  const [actorEmail, setActorEmail] = useState("");
  const [entityType, setEntityType] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getAuditLogs({
        actorEmail,
        entityType,
        from: from ? new Date(from).toISOString() : undefined,
        to: to ? new Date(`${to}T23:59:59`).toISOString() : undefined,
        page,
        pageSize,
      });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Denetim kayıtları alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [actorEmail, entityType, from, to, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const columns: Column<AdminAuditLogDto>[] = [
    {
      key: "date",
      header: "Tarih",
      render: (a) => (
        <span className="text-xs text-text-muted whitespace-nowrap">
          {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short", timeStyle: "medium" }).format(
            new Date(a.createdAt)
          )}
        </span>
      ),
    },
    {
      key: "actor",
      header: "Aktör",
      render: (a) => <span className="text-xs font-mono">{a.actorEmail ?? "-"}</span>,
    },
    {
      key: "action",
      header: "İşlem / Varlık",
      render: (a) => (
        <div className="text-xs">
          <span className="font-semibold text-primary">{a.action}</span> · {a.entityType}
          <div className="text-text-muted font-mono truncate max-w-[180px]">{a.entityId}</div>
        </div>
      ),
    },
    {
      key: "changes",
      header: "Değişiklik (Önce / Sonra)",
      render: (a) => (
        <div className="text-[11px] font-mono max-w-md space-y-1">
          {a.oldValues && <div className="text-accent-dark truncate">− {a.oldValues}</div>}
          {a.newValues && <div className="text-primary truncate">+ {a.newValues}</div>}
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl text-primary">Denetim Günlüğü</h1>
        <p className="text-sm text-text-muted mt-1">
          Tüm yönetim yazma işlemlerinin salt okunur denetim kayıtları (kişisel veriler maskelenmiştir).
        </p>
      </div>

      <DataTable
        columns={columns}
        items={items}
        totalCount={totalCount}
        page={page}
        pageSize={pageSize}
        loading={loading}
        search={actorEmail}
        searchPlaceholder="Aktör e-posta (maskeli) ara..."
        onSearchChange={(val) => {
          setActorEmail(val);
          setPage(1);
        }}
        onPageChange={setPage}
        rowKey={(a) => a.id}
        filters={
          <>
            <input
              type="text"
              value={entityType}
              onChange={(e) => {
                setEntityType(e.target.value);
                setPage(1);
              }}
              placeholder="Varlık (Product, Order...)"
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
            />
            <input
              type="date"
              value={from}
              onChange={(e) => {
                setFrom(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
            />
            <input
              type="date"
              value={to}
              onChange={(e) => {
                setTo(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
            />
          </>
        }
      />
    </div>
  );
}
