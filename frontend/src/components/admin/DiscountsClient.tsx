"use client";

import React, { useCallback, useEffect, useState } from "react";
import { adminApi, type AdminDiscountDto } from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { CheckboxField, Field, SelectInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

export function DiscountsClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminDiscountDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);

  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [code, setCode] = useState("");
  const [discountType, setDiscountType] = useState(0);
  const [value, setValue] = useState("10");
  const [minOrderAmount, setMinOrderAmount] = useState("");
  const [maxUsageCount, setMaxUsageCount] = useState("");
  const [validUntil, setValidUntil] = useState("");
  const [isActive, setIsActive] = useState(true);
  const [saving, setSaving] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getDiscounts({ search, page, pageSize });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "İndirim kodları alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [search, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const openCreate = () => {
    setEditingId(null);
    setCode("");
    setDiscountType(0);
    setValue("10");
    setMinOrderAmount("");
    setMaxUsageCount("");
    setValidUntil("");
    setIsActive(true);
    setModalOpen(true);
  };

  const openEdit = (d: AdminDiscountDto) => {
    setEditingId(d.id);
    setCode(d.code);
    setDiscountType(d.discountType === 1 || d.discountType === "FixedAmount" ? 1 : 0);
    setValue(String(d.value));
    setMinOrderAmount(d.minOrderAmount ? String(d.minOrderAmount) : "");
    setMaxUsageCount(d.maxUsageCount ? String(d.maxUsageCount) : "");
    setValidUntil(d.validUntil ? d.validUntil.slice(0, 10) : "");
    setIsActive(d.isActive);
    setModalOpen(true);
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload = {
        code: code.trim().toUpperCase(),
        discountType,
        value: Number(value),
        minOrderAmount: minOrderAmount ? Number(minOrderAmount) : null,
        maxUsageCount: maxUsageCount ? Number(maxUsageCount) : null,
        validFrom: null,
        validUntil: validUntil ? new Date(`${validUntil}T23:59:59Z`).toISOString() : null,
        isActive,
      };
      if (editingId) {
        await adminApi.updateDiscount(editingId, payload);
        notify("İndirim kodu güncellendi.", "success");
      } else {
        await adminApi.createDiscount(payload);
        notify("İndirim kodu oluşturuldu.", "success");
      }
      setModalOpen(false);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Kaydedilemedi.", "error");
    } finally {
      setSaving(false);
    }
  };

  const columns: Column<AdminDiscountDto>[] = [
    { key: "code", header: "Kod", render: (d) => <span className="font-mono font-semibold text-primary">{d.code}</span> },
    {
      key: "value",
      header: "İndirim",
      render: (d) => (
        <span>
          {d.discountType === 0 || d.discountType === "Percentage" ? `%${d.value}` : `${d.value} TRY`}
        </span>
      ),
    },
    {
      key: "usage",
      header: "Kullanım",
      render: (d) => <span>{d.usageCount} / {d.maxUsageCount ?? "∞"}</span>,
    },
    {
      key: "status",
      header: "Durum",
      render: (d) => (
        <span className={`px-2 py-0.5 rounded-full text-xs ${d.isActive ? "bg-primary/15 text-primary" : "bg-surface text-text-muted"}`}>
          {d.isActive ? "Aktif" : "Pasif"}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (d) => (
        <div className="space-x-2">
          <button type="button" onClick={() => openEdit(d)} className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary">
            Düzenle
          </button>
          {d.isActive && (
            <button
              type="button"
              onClick={async () => {
                await adminApi.deleteDiscount(d.id);
                notify("Kod pasife alındı.", "success");
                await load();
              }}
              className="px-2.5 py-1 rounded border border-accent/40 text-xs text-accent-dark"
            >
              Pasife Al
            </button>
          )}
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">İndirim Kodları</h1>
          <p className="text-sm text-text-muted mt-1">Kampanya ve indirim kodlarını yönetin.</p>
        </div>
        <button type="button" onClick={openCreate} className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium">
          + Yeni İndirim Kodu
        </button>
      </div>

      <DataTable
        columns={columns}
        items={items}
        totalCount={totalCount}
        page={page}
        pageSize={pageSize}
        loading={loading}
        search={search}
        searchPlaceholder="Kod ara..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
        onPageChange={setPage}
        rowKey={(d) => d.id}
      />

      {modalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form onSubmit={handleSave} className="w-full max-w-md rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4">
            <h3 className="font-serif text-xl text-primary">{editingId ? "Kodu Düzenle" : "Yeni İndirim Kodu"}</h3>
            <Field label="Kod" required>
              <TextInput value={code} onChange={(e) => setCode(e.target.value)} placeholder="ATOLYE10" required />
            </Field>
            <div className="grid grid-cols-2 gap-3">
              <Field label="Tür">
                <SelectInput value={String(discountType)} onChange={(e) => setDiscountType(Number(e.target.value))}>
                  <option value="0">Yüzde (%)</option>
                  <option value="1">Sabit Tutar (TRY)</option>
                </SelectInput>
              </Field>
              <Field label="Değer" required>
                <TextInput type="number" step="0.01" min="0.01" value={value} onChange={(e) => setValue(e.target.value)} required />
              </Field>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <Field label="Min. Sipariş (TRY)">
                <TextInput type="number" step="0.01" value={minOrderAmount} onChange={(e) => setMinOrderAmount(e.target.value)} />
              </Field>
              <Field label="Maks. Kullanım">
                <TextInput type="number" min="1" value={maxUsageCount} onChange={(e) => setMaxUsageCount(e.target.value)} />
              </Field>
            </div>
            <Field label="Son Geçerlilik Tarihi">
              <TextInput type="date" value={validUntil} onChange={(e) => setValidUntil(e.target.value)} />
            </Field>
            <CheckboxField label="Aktif" checked={isActive} onChange={setIsActive} />
            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setModalOpen(false)} className="px-4 py-2 rounded-md border border-sage/50 text-sm">
                Vazgeç
              </button>
              <button type="submit" disabled={saving} className="px-4 py-2 rounded-md bg-primary text-white text-sm">
                {saving ? "Kaydediliyor..." : "Kaydet"}
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
