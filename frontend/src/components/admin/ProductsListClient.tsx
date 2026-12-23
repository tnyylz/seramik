"use client";

import React, { useCallback, useEffect, useState } from "react";
import { Link } from "@/i18n/routing";
import {
  adminApi,
  type AdminCategoryDto,
  type AdminProductListItemDto,
} from "@/lib/admin-api";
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

export function ProductsListClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminProductListItemDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 15;
  const [search, setSearch] = useState("");
  const [categoryId, setCategoryId] = useState("");
  const [productType, setProductType] = useState("");
  const [isActive, setIsActive] = useState("");
  const [sortBy, setSortBy] = useState("sort_order");
  const [sortDir, setSortDir] = useState<"asc" | "desc">("asc");
  const [loading, setLoading] = useState(true);
  const [categories, setCategories] = useState<AdminCategoryDto[]>([]);
  const [deleteTarget, setDeleteTarget] = useState<AdminProductListItemDto | null>(null);
  const [deleting, setDeleting] = useState(false);

  useEffect(() => {
    adminApi
      .getCategories({ page: 1, pageSize: 100 })
      .then((res) => setCategories(res.items))
      .catch(() => {});
  }, []);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getProducts({
        search,
        categoryId,
        productType,
        isActive,
        sortBy,
        sortDir,
        page,
        pageSize,
      });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Ürünler yüklenemedi.", "error");
    } finally {
      setLoading(false);
    }
  }, [search, categoryId, productType, isActive, sortBy, sortDir, page, notify]);

  useEffect(() => {
    const timer = setTimeout(load, 200);
    return () => clearTimeout(timer);
  }, [load]);

  const handleSort = (key: string) => {
    if (sortBy === key) {
      setSortDir((prev) => (prev === "asc" ? "desc" : "asc"));
    } else {
      setSortBy(key);
      setSortDir("asc");
    }
    setPage(1);
  };

  const handleDelete = async () => {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await adminApi.deleteProduct(deleteTarget.id);
      notify("Ürün silindi.", "success");
      setDeleteTarget(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Ürün silinemedi.", "error");
    } finally {
      setDeleting(false);
    }
  };

  const columns: Column<AdminProductListItemDto>[] = [
    {
      key: "name",
      header: "Ürün",
      sortKey: "name",
      render: (p) => (
        <div className="flex items-center gap-3">
          {p.thumbnailUrl ? (
            // eslint-disable-next-line @next/next/no-img-element
            <img
              src={p.thumbnailUrl}
              alt={p.nameTr}
              className="h-10 w-10 rounded-md object-cover border border-sage/30 shrink-0"
            />
          ) : (
            <div className="h-10 w-10 rounded-md bg-surface flex items-center justify-center text-xs text-text-muted shrink-0">
              —
            </div>
          )}
          <div className="min-w-0">
            <Link
              href={`/admin/urunler/${p.id}`}
              className="font-medium text-primary hover:underline block truncate"
            >
              {p.nameTr}
            </Link>
            <div className="text-xs text-text-muted truncate">{p.slugTr}</div>
          </div>
        </div>
      ),
    },
    {
      key: "category",
      header: "Kategori",
      render: (p) => <span className="text-text-muted">{p.categoryNameTr}</span>,
    },
    {
      key: "type",
      header: "Tür",
      render: (p) => {
        const isUnique = p.productType === 0 || p.productType === "Unique";
        return (
          <span className="px-2 py-0.5 rounded-full text-xs bg-surface text-primary">
            {isUnique ? "Tekil" : `Çoklu (${p.variantCount})`}
          </span>
        );
      },
    },
    {
      key: "price",
      header: "Fiyat",
      sortKey: "price",
      render: (p) => <span className="font-medium">{formatTry(p.basePrice)}</span>,
    },
    {
      key: "stock",
      header: "Stok",
      render: (p) => (
        <span className={p.availableStock <= 3 ? "text-accent-dark font-medium" : "text-text"}>
          {p.availableStock} {p.reservedStock > 0 ? `(${p.reservedStock} rez.)` : ""}
        </span>
      ),
    },
    {
      key: "status",
      header: "Durum",
      render: (p) => (
        <span
          className={`px-2 py-0.5 rounded-full text-xs font-medium ${
            p.isActive ? "bg-primary/15 text-primary" : "bg-surface text-text-muted"
          }`}
        >
          {p.isActive ? "Aktif" : "Pasif"}
        </span>
      ),
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (p) => (
        <div className="flex items-center justify-end gap-2">
          <Link
            href={`/admin/urunler/${p.id}`}
            className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
          >
            Düzenle
          </Link>
          <button
            type="button"
            onClick={() => setDeleteTarget(p)}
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
          <h1 className="font-serif text-3xl text-primary">Ürünler</h1>
          <p className="text-sm text-text-muted mt-1">
            Katalog ürünlerini, varyasyonları ve görselleri yönetin.
          </p>
        </div>
        <Link
          href="/admin/urunler/yeni"
          className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark"
        >
          + Yeni Ürün
        </Link>
      </div>

      <DataTable
        columns={columns}
        items={items}
        totalCount={totalCount}
        page={page}
        pageSize={pageSize}
        loading={loading}
        search={search}
        searchPlaceholder="Ürün adı, slug veya SKU ara..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
        sortBy={sortBy}
        sortDir={sortDir}
        onSortChange={handleSort}
        onPageChange={setPage}
        rowKey={(p) => p.id}
        filters={
          <>
            <select
              value={categoryId}
              onChange={(e) => {
                setCategoryId(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
            >
              <option value="">Tüm Kategoriler</option>
              {categories.map((c) => {
                const trName = c.translations.find((t) => t.locale === "tr")?.name ?? "-";
                return (
                  <option key={c.id} value={c.id}>
                    {trName}
                  </option>
                );
              })}
            </select>
            <select
              value={productType}
              onChange={(e) => {
                setProductType(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
            >
              <option value="">Tüm Türler</option>
              <option value="0">Tekil (Unique)</option>
              <option value="1">Çoklu (Multiple)</option>
            </select>
            <select
              value={isActive}
              onChange={(e) => {
                setIsActive(e.target.value);
                setPage(1);
              }}
              className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
            >
              <option value="">Tüm Durumlar</option>
              <option value="true">Aktif</option>
              <option value="false">Pasif</option>
            </select>
          </>
        }
      />

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title="Ürünü Sil"
        description={`"${deleteTarget?.nameTr ?? ""}" ürünü pasife alınarak silinecektir (soft delete). Onaylıyor musunuz?`}
        confirmLabel="Evet, Sil"
        busy={deleting}
        onConfirm={handleDelete}
        onCancel={() => setDeleteTarget(null)}
      />
    </div>
  );
}
