"use client";

import React, { useCallback, useEffect, useState } from "react";
import {
  adminApi,
  type AdminStockItemDto,
  type StockMovementDto,
} from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { CheckboxField, Field, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

export function StockClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminStockItemDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [search, setSearch] = useState("");
  const [lowStockOnly, setLowStockOnly] = useState(false);
  const [loading, setLoading] = useState(true);

  const [movements, setMovements] = useState<StockMovementDto[]>([]);
  const [adjustTarget, setAdjustTarget] = useState<AdminStockItemDto | null>(null);
  const [delta, setDelta] = useState("1");
  const [note, setNote] = useState("");
  const [saving, setSaving] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const [stockRes, movRes] = await Promise.all([
        adminApi.getStock({ search, lowStockOnly, page, pageSize }),
        adminApi.getStockMovements({ page: 1, pageSize: 10 }),
      ]);
      setItems(stockRes.items);
      setTotalCount(stockRes.totalCount);
      setMovements(movRes.items);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Stok listesi alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [search, lowStockOnly, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const handleAdjust = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!adjustTarget) return;
    const numDelta = Number(delta);
    if (!numDelta || Number.isNaN(numDelta)) {
      notify("Miktar değişimi sıfırdan farklı bir tam sayı olmalıdır.", "error");
      return;
    }
    if (!note.trim()) {
      notify("Stok düzeltme nedeni zorunludur.", "error");
      return;
    }
    setSaving(true);
    try {
      await adminApi.adjustStock({
        productId: adjustTarget.productId,
        productVariantId: adjustTarget.productVariantId,
        quantityDelta: numDelta,
        note: note.trim(),
      });
      notify("Stok güncellendi ve harekete işlendi.", "success");
      setAdjustTarget(null);
      setDelta("1");
      setNote("");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Stok güncellenemedi.", "error");
    } finally {
      setSaving(false);
    }
  };

  const columns: Column<AdminStockItemDto>[] = [
    {
      key: "product",
      header: "Ürün / Varyasyon",
      render: (s) => (
        <div>
          <div className="font-medium text-text">{s.productNameTr}</div>
          {s.variantLabel && (
            <div className="text-xs text-text-muted">
              {s.variantLabel} {s.sku ? `· ${s.sku}` : ""}
            </div>
          )}
        </div>
      ),
    },
    {
      key: "onHand",
      header: "Eldeki",
      render: (s) => <span>{s.quantityOnHand}</span>,
    },
    {
      key: "reserved",
      header: "Rezerve",
      render: (s) => <span className="text-text-muted">{s.quantityReserved}</span>,
    },
    {
      key: "available",
      header: "Satılabilir",
      render: (s) => (
        <span
          className={`px-2 py-0.5 rounded-full text-xs font-medium ${
            s.availableQuantity <= 3 ? "bg-accent/15 text-accent-dark" : "bg-surface text-primary"
          }`}
        >
          {s.availableQuantity}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (s) => (
        <button
          type="button"
          onClick={() => {
            setAdjustTarget(s);
            setDelta("1");
            setNote("");
          }}
          className="px-3 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
        >
          Giriş / Düzelt
        </button>
      ),
    },
  ];

  return (
    <div className="space-y-8">
      <div>
        <h1 className="font-serif text-3xl text-primary">Stok Yönetimi</h1>
        <p className="text-sm text-text-muted mt-1">
          Ürün ve varyasyon bazında mevcut/rezerve stokları görüntüleyin, neden belirterek güncelleyin.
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
        searchPlaceholder="Ürün adı veya SKU ara..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
        onPageChange={setPage}
        rowKey={(s) => s.stockItemId}
        filters={
          <CheckboxField
            label="Sadece Düşük Stok (≤ 3)"
            checked={lowStockOnly}
            onChange={(c) => {
              setLowStockOnly(c);
              setPage(1);
            }}
          />
        }
      />

      {/* Son Stok Hareketleri */}
      <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
        <h2 className="font-serif text-xl text-primary">Son Stok Hareketleri</h2>
        {movements.length === 0 ? (
          <p className="text-sm text-text-muted">Henüz stok hareketi yok.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead className="border-b border-sage/20 text-text-muted">
                <tr>
                  <th className="py-2 pr-3">Tarih</th>
                  <th className="py-2 pr-3">Tür</th>
                  <th className="py-2 pr-3">Değişim</th>
                  <th className="py-2 pr-3">Neden / Not</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-sage/15">
                {movements.map((m) => (
                  <tr key={m.id}>
                    <td className="py-2 pr-3 text-text-muted">
                      {new Intl.DateTimeFormat("tr-TR", {
                        dateStyle: "short",
                        timeStyle: "short",
                      }).format(new Date(m.createdAt))}
                    </td>
                    <td className="py-2 pr-3">{m.movementType}</td>
                    <td className={`py-2 pr-3 font-medium ${m.quantity > 0 ? "text-primary" : "text-accent-dark"}`}>
                      {m.quantity > 0 ? `+${m.quantity}` : m.quantity}
                    </td>
                    <td className="py-2 pr-3">{m.note ?? m.referenceType ?? "-"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {/* Stok Düzeltme Modalı */}
      {adjustTarget && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleAdjust}
            className="w-full max-w-md rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4"
          >
            <h3 className="font-serif text-xl text-primary">Stok Girişi / Düzeltme</h3>
            <div className="text-xs text-text-muted">
              <strong>{adjustTarget.productNameTr}</strong>
              {adjustTarget.variantLabel ? ` · ${adjustTarget.variantLabel}` : ""}
              <div>
                Eldeki: {adjustTarget.quantityOnHand} · Rezerve: {adjustTarget.quantityReserved}
              </div>
            </div>
            <Field label="Miktar Değişimi (+ giriş, - çıkış)" required>
              <TextInput
                type="number"
                value={delta}
                onChange={(e) => setDelta(e.target.value)}
                required
              />
            </Field>
            <Field label="Düzeltme Nedeni" required hint="StockMovement kaydına işlenir.">
              <TextInput
                value={note}
                onChange={(e) => setNote(e.target.value)}
                placeholder="Örn: Fırından yeni parti girişi / Kırık ürün düşümü"
                required
              />
            </Field>
            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                disabled={saving}
                onClick={() => setAdjustTarget(null)}
                className="px-4 py-2 rounded-md border border-sage/50 text-sm hover:bg-surface"
              >
                Vazgeç
              </button>
              <button
                type="submit"
                disabled={saving}
                className="px-4 py-2 rounded-md bg-primary text-white text-sm font-medium hover:bg-primary-light disabled:opacity-50"
              >
                {saving ? "Kaydediliyor..." : "Kaydet"}
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
