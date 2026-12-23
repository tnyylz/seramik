"use client";

import React, { useCallback, useEffect, useState } from "react";
import { adminApi, type AdminLocationDto } from "@/lib/admin-api";
import { ConfirmDialog } from "./ConfirmDialog";
import { CheckboxField, Field, TextAreaInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

export function LocationsClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminLocationDto[]>([]);
  const [loading, setLoading] = useState(true);

  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [name, setName] = useState("");
  const [address, setAddress] = useState("");
  const [city, setCity] = useState("İstanbul");
  const [isActive, setIsActive] = useState(true);
  const [saving, setSaving] = useState(false);

  const [deleteTarget, setDeleteTarget] = useState<AdminLocationDto | null>(null);
  const [deleting, setDeleting] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      setItems(await adminApi.getLocations());
    } catch (err) {
      notify(err instanceof Error ? err.message : "Mekânlar alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [notify]);

  useEffect(() => {
    load();
  }, [load]);

  const openCreate = () => {
    setEditingId(null);
    setName("");
    setAddress("");
    setCity("İstanbul");
    setIsActive(true);
    setModalOpen(true);
  };

  const openEdit = (loc: AdminLocationDto) => {
    setEditingId(loc.id);
    setName(loc.name);
    setAddress(loc.address);
    setCity(loc.city);
    setIsActive(loc.isActive);
    setModalOpen(true);
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload = { name: name.trim(), address: address.trim(), city: city.trim(), isActive };
      if (editingId) {
        await adminApi.updateLocation(editingId, payload);
        notify("Mekân güncellendi.", "success");
      } else {
        await adminApi.createLocation(payload);
        notify("Mekân eklendi.", "success");
      }
      setModalOpen(false);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Mekân kaydedilemedi.", "error");
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async () => {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await adminApi.deleteLocation(deleteTarget.id);
      notify("Mekân silindi.", "success");
      setDeleteTarget(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Mekân silinemedi.", "error");
    } finally {
      setDeleting(false);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">Mekânlar</h1>
          <p className="text-sm text-text-muted mt-1">Atölye ve etkinlik mekânlarını yönetin.</p>
        </div>
        <button
          type="button"
          onClick={openCreate}
          className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark"
        >
          + Yeni Mekân
        </button>
      </div>

      <div className="overflow-x-auto rounded-xl border border-sage/30 bg-white/85 shadow-sm">
        <table className="w-full text-left text-sm">
          <thead className="border-b border-sage/30 bg-surface/60 text-xs uppercase tracking-wide text-text-muted">
            <tr>
              <th className="px-4 py-3">Ad</th>
              <th className="px-4 py-3">Şehir</th>
              <th className="px-4 py-3">Adres</th>
              <th className="px-4 py-3">Durum</th>
              <th className="px-4 py-3 text-right">İşlem</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-sage/20">
            {loading ? (
              <tr>
                <td colSpan={5} className="px-4 py-8 text-center text-text-muted">
                  Yükleniyor...
                </td>
              </tr>
            ) : items.length === 0 ? (
              <tr>
                <td colSpan={5} className="px-4 py-8 text-center text-text-muted">
                  Mekân kaydı yok.
                </td>
              </tr>
            ) : (
              items.map((loc) => (
                <tr key={loc.id} className="hover:bg-surface/30">
                  <td className="px-4 py-3 font-medium text-primary">{loc.name}</td>
                  <td className="px-4 py-3">{loc.city}</td>
                  <td className="px-4 py-3 text-xs text-text-muted">{loc.address}</td>
                  <td className="px-4 py-3">
                    <span
                      className={`px-2 py-0.5 rounded-full text-xs font-medium ${
                        loc.isActive ? "bg-primary/15 text-primary" : "bg-surface text-text-muted"
                      }`}
                    >
                      {loc.isActive ? "Aktif" : "Pasif"}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-right space-x-2">
                    <button
                      type="button"
                      onClick={() => openEdit(loc)}
                      className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
                    >
                      Düzenle
                    </button>
                    <button
                      type="button"
                      onClick={() => setDeleteTarget(loc)}
                      className="px-2.5 py-1 rounded border border-accent/40 text-xs text-accent-dark hover:bg-accent/10"
                    >
                      Sil
                    </button>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      {modalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleSave}
            className="w-full max-w-md rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4"
          >
            <h3 className="font-serif text-xl text-primary">
              {editingId ? "Mekân Düzenle" : "Yeni Mekân"}
            </h3>
            <Field label="Mekân Adı" required>
              <TextInput value={name} onChange={(e) => setName(e.target.value)} required />
            </Field>
            <Field label="Şehir" required>
              <TextInput value={city} onChange={(e) => setCity(e.target.value)} required />
            </Field>
            <Field label="Adres" required>
              <TextAreaInput rows={3} value={address} onChange={(e) => setAddress(e.target.value)} required />
            </Field>
            <CheckboxField label="Aktif" checked={isActive} onChange={setIsActive} />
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
        title="Mekânı Sil"
        description={`"${deleteTarget?.name ?? ""}" mekânı silinecektir. Onaylıyor musunuz?`}
        confirmLabel="Evet, Sil"
        busy={deleting}
        onConfirm={handleDelete}
        onCancel={() => setDeleteTarget(null)}
      />
    </div>
  );
}
