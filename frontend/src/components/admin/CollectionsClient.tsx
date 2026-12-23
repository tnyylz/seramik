"use client";

import React, { useCallback, useEffect, useState } from "react";
import {
  adminApi,
  type AdminCollectionDto,
  type CollectionTranslationInputDto,
} from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { ConfirmDialog } from "./ConfirmDialog";
import { CheckboxField, Field, TextAreaInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

function slugify(val: string): string {
  return val
    .toLowerCase()
    .replace(/ğ/g, "g")
    .replace(/ü/g, "u")
    .replace(/ş/g, "s")
    .replace(/ı/g, "i")
    .replace(/ö/g, "o")
    .replace(/ç/g, "c")
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "");
}

const emptyColTrans = (locale: "tr" | "en"): CollectionTranslationInputDto => ({
  locale,
  name: "",
  description: "",
});

export function CollectionsClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminCollectionDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [search, setSearch] = useState("");
  const [isActiveFilter, setIsActiveFilter] = useState("");
  const [loading, setLoading] = useState(true);

  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [localeTab, setLocaleTab] = useState<"tr" | "en">("tr");
  const [slug, setSlug] = useState("");
  const [sortOrder, setSortOrder] = useState("0");
  const [isActive, setIsActive] = useState(true);
  const [trTrans, setTrTrans] = useState<CollectionTranslationInputDto>(emptyColTrans("tr"));
  const [enTrans, setEnTrans] = useState<CollectionTranslationInputDto>(emptyColTrans("en"));
  const [saving, setSaving] = useState(false);

  const [deleteTarget, setDeleteTarget] = useState<AdminCollectionDto | null>(null);
  const [deleting, setDeleting] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getCollections({ search, isActive: isActiveFilter, page, pageSize });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Koleksiyonlar alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [search, isActiveFilter, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const openCreate = () => {
    setEditingId(null);
    setSlug("");
    setSortOrder("0");
    setIsActive(true);
    setTrTrans(emptyColTrans("tr"));
    setEnTrans(emptyColTrans("en"));
    setLocaleTab("tr");
    setModalOpen(true);
  };

  const openEdit = (c: AdminCollectionDto) => {
    setEditingId(c.id);
    setSlug(c.slug);
    setSortOrder(String(c.sortOrder));
    setIsActive(c.isActive);
    const tr = c.translations.find((t) => t.locale === "tr");
    const en = c.translations.find((t) => t.locale === "en");
    setTrTrans(tr ? { ...emptyColTrans("tr"), ...tr } : emptyColTrans("tr"));
    setEnTrans(en ? { ...emptyColTrans("en"), ...en } : emptyColTrans("en"));
    setLocaleTab("tr");
    setModalOpen(true);
  };

  const currentTrans = localeTab === "tr" ? trTrans : enTrans;
  const setCurrentTrans = (patch: Partial<CollectionTranslationInputDto>) => {
    if (localeTab === "tr") setTrTrans((p) => ({ ...p, ...patch }));
    else setEnTrans((p) => ({ ...p, ...patch }));
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!trTrans.name.trim() || !slug.trim()) {
      notify("Türkçe koleksiyon adı ve slug zorunludur.", "error");
      setLocaleTab("tr");
      return;
    }
    const translations: CollectionTranslationInputDto[] = [trTrans];
    if (enTrans.name.trim()) translations.push(enTrans);

    setSaving(true);
    try {
      const payload = {
        slug: slug.trim().toLowerCase(),
        sortOrder: Number(sortOrder) || 0,
        isActive,
        translations,
      };
      if (editingId) {
        await adminApi.updateCollection(editingId, payload);
        notify("Koleksiyon güncellendi.", "success");
      } else {
        await adminApi.createCollection(payload);
        notify("Koleksiyon oluşturuldu.", "success");
      }
      setModalOpen(false);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Koleksiyon kaydedilemedi.", "error");
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async () => {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await adminApi.deleteCollection(deleteTarget.id);
      notify("Koleksiyon silindi.", "success");
      setDeleteTarget(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Koleksiyon silinemedi.", "error");
    } finally {
      setDeleting(false);
    }
  };

  const columns: Column<AdminCollectionDto>[] = [
    {
      key: "name",
      header: "Koleksiyon (TR / EN)",
      render: (c) => {
        const tr = c.translations.find((t) => t.locale === "tr");
        const en = c.translations.find((t) => t.locale === "en");
        return (
          <div>
            <div className="font-medium text-text">{tr?.name ?? "-"}</div>
            <div className="text-xs text-text-muted">
              /{c.slug} {en ? `· EN: ${en.name}` : ""}
            </div>
          </div>
        );
      },
    },
    { key: "sortOrder", header: "Sıra", render: (c) => <span>{c.sortOrder}</span> },
    { key: "count", header: "Ürün", render: (c) => <span>{c.productCount}</span> },
    {
      key: "status",
      header: "Durum",
      render: (c) => (
        <span
          className={`px-2 py-0.5 rounded-full text-xs font-medium ${
            c.isActive ? "bg-primary/15 text-primary" : "bg-surface text-text-muted"
          }`}
        >
          {c.isActive ? "Aktif" : "Pasif"}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (c) => (
        <div className="flex items-center justify-end gap-2">
          <button
            type="button"
            onClick={() => openEdit(c)}
            className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
          >
            Düzenle
          </button>
          <button
            type="button"
            onClick={() => setDeleteTarget(c)}
            className="px-2.5 py-1 rounded border border-accent/40 text-xs text-accent-dark hover:bg-accent/10"
          >
            Sil
          </button>
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">Koleksiyonlar</h1>
          <p className="text-sm text-text-muted mt-1">TR/EN koleksiyon tanımları ve sıralama.</p>
        </div>
        <button
          type="button"
          onClick={openCreate}
          className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark"
        >
          + Yeni Koleksiyon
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
        searchPlaceholder="Koleksiyon adı veya slug ara..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
        onPageChange={setPage}
        rowKey={(c) => c.id}
        filters={
          <select
            value={isActiveFilter}
            onChange={(e) => {
              setIsActiveFilter(e.target.value);
              setPage(1);
            }}
            className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
          >
            <option value="">Tüm Durumlar</option>
            <option value="true">Aktif</option>
            <option value="false">Pasif</option>
          </select>
        }
      />

      {modalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleSave}
            className="w-full max-w-lg rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4 max-h-[90vh] overflow-y-auto"
          >
            <div className="flex items-center justify-between">
              <h3 className="font-serif text-xl text-primary">
                {editingId ? "Koleksiyon Düzenle" : "Yeni Koleksiyon"}
              </h3>
              <div className="flex rounded-md border border-sage/40 overflow-hidden text-xs font-medium">
                <button
                  type="button"
                  onClick={() => setLocaleTab("tr")}
                  className={`px-3 py-1 ${localeTab === "tr" ? "bg-primary text-white" : "bg-white"}`}
                >
                  TR
                </button>
                <button
                  type="button"
                  onClick={() => setLocaleTab("en")}
                  className={`px-3 py-1 ${localeTab === "en" ? "bg-primary text-white" : "bg-white"}`}
                >
                  EN
                </button>
              </div>
            </div>

            <Field label={`Ad (${localeTab.toUpperCase()})`} required={localeTab === "tr"}>
              <TextInput
                value={currentTrans.name}
                onChange={(e) => {
                  const name = e.target.value;
                  setCurrentTrans({ name });
                  if (localeTab === "tr" && !slug) setSlug(slugify(name));
                }}
              />
            </Field>
            <Field label="Slug" required>
              <TextInput value={slug} onChange={(e) => setSlug(e.target.value)} />
            </Field>
            <Field label={`Açıklama (${localeTab.toUpperCase()})`}>
              <TextAreaInput
                rows={2}
                value={currentTrans.description ?? ""}
                onChange={(e) => setCurrentTrans({ description: e.target.value })}
              />
            </Field>

            <div className="grid grid-cols-2 gap-4 items-center">
              <Field label="Sıralama">
                <TextInput
                  type="number"
                  value={sortOrder}
                  onChange={(e) => setSortOrder(e.target.value)}
                />
              </Field>
              <div className="pt-4">
                <CheckboxField label="Aktif" checked={isActive} onChange={setIsActive} />
              </div>
            </div>

            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                disabled={saving}
                onClick={() => setModalOpen(false)}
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

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title="Koleksiyonu Sil"
        description="Bu koleksiyon pasife alınarak silinecektir. Onaylıyor musunuz?"
        confirmLabel="Evet, Sil"
        busy={deleting}
        onConfirm={handleDelete}
        onCancel={() => setDeleteTarget(null)}
      />
    </div>
  );
}
