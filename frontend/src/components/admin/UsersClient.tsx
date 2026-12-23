"use client";

import React, { useCallback, useEffect, useState } from "react";
import { adminApi, type AdminUserListItemDto } from "@/lib/admin-api";
import { DataTable, type Column } from "./DataTable";
import { CheckboxField, Field, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

export function UsersClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminUserListItemDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);

  const [roleUser, setRoleUser] = useState<AdminUserListItemDto | null>(null);
  const [selectedRoles, setSelectedRoles] = useState<string[]>([]);

  const [anonUser, setAnonUser] = useState<AdminUserListItemDto | null>(null);
  const [adminPassword, setAdminPassword] = useState("");
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getUsers({ search, page, pageSize });
      setItems(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Kullanıcılar alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [search, page, notify]);

  useEffect(() => {
    const t = setTimeout(load, 200);
    return () => clearTimeout(t);
  }, [load]);

  const handleSaveRoles = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!roleUser) return;
    setBusy(true);
    try {
      await adminApi.updateUserRoles(roleUser.id, selectedRoles);
      notify("Roller güncellendi.", "success");
      setRoleUser(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Roller güncellenemedi.", "error");
    } finally {
      setBusy(false);
    }
  };

  const handleAnonymize = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!anonUser || !adminPassword) return;
    setBusy(true);
    try {
      await adminApi.anonymizeUser(anonUser.id, adminPassword);
      notify("Kullanıcı KVKK kapsamında anonimleştirildi.", "success");
      setAnonUser(null);
      setAdminPassword("");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Anonimleştirme başarısız.", "error");
    } finally {
      setBusy(false);
    }
  };

  const columns: Column<AdminUserListItemDto>[] = [
    {
      key: "user",
      header: "Kullanıcı",
      render: (u) => (
        <div>
          <div className="font-medium text-text">
            {u.firstName} {u.lastName}
          </div>
          <div className="text-xs text-text-muted">{u.email}</div>
        </div>
      ),
    },
    {
      key: "roles",
      header: "Roller",
      render: (u) => (
        <div className="flex flex-wrap gap-1">
          {u.roles.map((r) => (
            <span key={r} className="px-2 py-0.5 rounded-full text-xs bg-surface text-primary">
              {r}
            </span>
          ))}
        </div>
      ),
    },
    {
      key: "status",
      header: "Durum",
      render: (u) => {
        const locked = u.lockoutEnd && new Date(u.lockoutEnd) > new Date();
        return (
          <span className="text-xs text-text-muted">
            {u.isDeleted ? "Anonim/Silinmiş" : locked ? "Kilitli" : u.twoFactorEnabled ? "Aktif (2FA)" : "Aktif"}
          </span>
        );
      },
    },
    {
      key: "actions",
      header: "İşlem",
      className: "text-right",
      render: (u) => {
        const locked = Boolean(u.lockoutEnd && new Date(u.lockoutEnd) > new Date());
        return (
          <div className="flex items-center justify-end gap-2">
            <button
              type="button"
              onClick={() => {
                setRoleUser(u);
                setSelectedRoles(u.roles);
              }}
              className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary"
            >
              Roller
            </button>
            <button
              type="button"
              onClick={async () => {
                if (locked) await adminApi.unlockUser(u.id);
                else await adminApi.lockUser(u.id);
                notify(locked ? "Kilit açıldı." : "Hesap kilitlendi.", "success");
                await load();
              }}
              className="px-2.5 py-1 rounded border border-sage/50 text-xs"
            >
              {locked ? "Kilidi Aç" : "Kilitle"}
            </button>
            {!u.isDeleted && (
              <button
                type="button"
                onClick={() => {
                  setAnonUser(u);
                  setAdminPassword("");
                }}
                className="px-2.5 py-1 rounded border border-accent/40 text-xs text-accent-dark"
              >
                KVKK Anonimleştir
              </button>
            )}
          </div>
        );
      },
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl text-primary">Kullanıcı Yönetimi</h1>
        <p className="text-sm text-text-muted mt-1">
          Rol atama, hesap kilitleme ve KVKK anonimleştirme işlemleri (Yalnızca Admin).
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
        searchPlaceholder="Ad, soyad veya e-posta ara..."
        onSearchChange={(val) => {
          setSearch(val);
          setPage(1);
        }}
        onPageChange={setPage}
        rowKey={(u) => u.id}
      />

      {roleUser && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleSaveRoles}
            className="w-full max-w-sm rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4"
          >
            <h3 className="font-serif text-xl text-primary">Rol Düzenle</h3>
            <div className="text-xs text-text-muted">{roleUser.email}</div>
            <div className="space-y-2">
              {["Admin", "Staff", "Customer"].map((role) => (
                <CheckboxField
                  key={role}
                  label={role}
                  checked={selectedRoles.includes(role)}
                  onChange={(c) =>
                    setSelectedRoles((prev) => (c ? [...prev, role] : prev.filter((r) => r !== role)))
                  }
                />
              ))}
            </div>
            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setRoleUser(null)} className="px-4 py-2 rounded-md border border-sage/50 text-sm">
                Vazgeç
              </button>
              <button type="submit" disabled={busy} className="px-4 py-2 rounded-md bg-primary text-white text-sm">
                Kaydet
              </button>
            </div>
          </form>
        </div>
      )}

      {anonUser && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleAnonymize}
            className="w-full max-w-md rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4"
          >
            <h3 className="font-serif text-xl text-accent-dark">KVKK Anonimleştirme Onayı</h3>
            <p className="text-xs text-text-muted">
              <strong>{anonUser.email}</strong> hesabının kişisel verileri kalıcı olarak anonimleştirilecektir. Devam etmek için kendi yönetici parolanızı girin.
            </p>
            <Field label="Yönetici Parolanız" required>
              <TextInput
                type="password"
                value={adminPassword}
                onChange={(e) => setAdminPassword(e.target.value)}
                required
              />
            </Field>
            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setAnonUser(null)} className="px-4 py-2 rounded-md border border-sage/50 text-sm">
                Vazgeç
              </button>
              <button type="submit" disabled={busy} className="px-4 py-2 rounded-md bg-accent-dark text-white text-sm">
                Anonimleştir
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
