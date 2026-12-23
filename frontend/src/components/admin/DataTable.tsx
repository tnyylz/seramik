"use client";

import React from "react";

export interface Column<T> {
  key: string;
  header: string;
  sortKey?: string;
  render: (item: T) => React.ReactNode;
  className?: string;
}

interface DataTableProps<T> {
  columns: Column<T>[];
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  loading?: boolean;
  emptyText?: string;
  search?: string;
  searchPlaceholder?: string;
  onSearchChange?: (val: string) => void;
  sortBy?: string;
  sortDir?: "asc" | "desc";
  onSortChange?: (sortKey: string) => void;
  onPageChange: (nextPage: number) => void;
  filters?: React.ReactNode;
  rowKey: (item: T) => string;
}

export function DataTable<T>({
  columns,
  items,
  totalCount,
  page,
  pageSize,
  loading = false,
  emptyText = "Kayıt bulunamadı.",
  search,
  searchPlaceholder = "Ara...",
  onSearchChange,
  sortBy,
  sortDir,
  onSortChange,
  onPageChange,
  filters,
  rowKey,
}: DataTableProps<T>) {
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));

  return (
    <div className="space-y-4">
      {(onSearchChange || filters) && (
        <div className="flex flex-wrap items-center gap-3 bg-white/80 border border-sage/30 rounded-xl p-3">
          {onSearchChange && (
            <input
              type="search"
              value={search ?? ""}
              onChange={(e) => onSearchChange(e.target.value)}
              placeholder={searchPlaceholder}
              className="w-full sm:w-64 rounded-md border border-sage/50 bg-white px-3 py-1.5 text-sm text-text focus:border-primary focus:outline-none"
            />
          )}
          {filters}
        </div>
      )}

      <div className="overflow-x-auto rounded-xl border border-sage/30 bg-white/85 shadow-sm">
        <table className="w-full text-left text-sm">
          <thead className="border-b border-sage/30 bg-surface/60 text-xs uppercase tracking-wide text-text-muted">
            <tr>
              {columns.map((col) => {
                const isSorted = col.sortKey && sortBy === col.sortKey;
                return (
                  <th key={col.key} className={`px-4 py-3 font-medium ${col.className ?? ""}`}>
                    {col.sortKey && onSortChange ? (
                      <button
                        type="button"
                        onClick={() => onSortChange(col.sortKey!)}
                        className="inline-flex items-center gap-1 hover:text-primary"
                      >
                        <span>{col.header}</span>
                        {isSorted && <span>{sortDir === "desc" ? "↓" : "↑"}</span>}
                      </button>
                    ) : (
                      col.header
                    )}
                  </th>
                );
              })}
            </tr>
          </thead>
          <tbody className="divide-y divide-sage/20">
            {loading ? (
              <tr>
                <td colSpan={columns.length} className="px-4 py-8 text-center text-text-muted">
                  Yükleniyor...
                </td>
              </tr>
            ) : items.length === 0 ? (
              <tr>
                <td colSpan={columns.length} className="px-4 py-8 text-center text-text-muted">
                  {emptyText}
                </td>
              </tr>
            ) : (
              items.map((item) => (
                <tr key={rowKey(item)} className="hover:bg-surface/30 transition-colors">
                  {columns.map((col) => (
                    <td key={col.key} className={`px-4 py-3 align-middle ${col.className ?? ""}`}>
                      {col.render(item)}
                    </td>
                  ))}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <div className="flex items-center justify-between text-xs text-text-muted px-1">
        <span>
          Toplam <strong>{totalCount}</strong> kayıt · Sayfa {page} / {totalPages}
        </span>
        <div className="flex items-center gap-2">
          <button
            type="button"
            disabled={page <= 1 || loading}
            onClick={() => onPageChange(page - 1)}
            className="px-3 py-1.5 rounded-md border border-sage/40 bg-white hover:bg-surface disabled:opacity-40"
          >
            Önceki
          </button>
          <button
            type="button"
            disabled={page >= totalPages || loading}
            onClick={() => onPageChange(page + 1)}
            className="px-3 py-1.5 rounded-md border border-sage/40 bg-white hover:bg-surface disabled:opacity-40"
          >
            Sonraki
          </button>
        </div>
      </div>
    </div>
  );
}
