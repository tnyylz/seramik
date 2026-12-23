"use client";

import React, { useEffect, useState } from "react";
import { adminApi, type SiteSettingDto } from "@/lib/admin-api";
import { Field, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

export function SettingsClient() {
  const { notify } = useToast();
  const [settings, setSettings] = useState<SiteSettingDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    adminApi
      .getSettings()
      .then(setSettings)
      .catch((err) => notify(err instanceof Error ? err.message : "Ayarlar alınamadı.", "error"))
      .finally(() => setLoading(false));
  }, [notify]);

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const updated = await adminApi.updateSettings(settings);
      setSettings(updated);
      notify("Site ayarları kaydedildi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Ayarlar kaydedilemedi.", "error");
    } finally {
      setSaving(false);
    }
  };

  if (loading) return <div className="text-sm text-text-muted py-12">Yükleniyor...</div>;

  return (
    <div className="space-y-6 max-w-2xl">
      <div>
        <h1 className="font-serif text-3xl text-primary">Site Ayarları</h1>
        <p className="text-sm text-text-muted mt-1">
          Rezervasyon süresi, kargo, seans üretim ve iletişim ayarları (Yalnızca Admin).
        </p>
      </div>

      <form
        onSubmit={handleSave}
        className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4"
      >
        {settings.map((s, idx) => (
          <Field key={s.key} label={s.description || s.key} hint={`Anahtar: ${s.key}`}>
            <TextInput
              value={s.value}
              onChange={(e) => {
                const val = e.target.value;
                setSettings((prev) =>
                  prev.map((item, i) => (i === idx ? { ...item, value: val } : item))
                );
              }}
            />
          </Field>
        ))}

        <div className="flex justify-end pt-2">
          <button
            type="submit"
            disabled={saving}
            className="px-6 py-2.5 rounded-md bg-primary text-white text-sm font-medium hover:bg-primary-light disabled:opacity-50"
          >
            {saving ? "Kaydediliyor..." : "Ayarları Kaydet"}
          </button>
        </div>
      </form>
    </div>
  );
}
