"use client";

import React, { useCallback, useEffect, useState } from "react";
import {
  adminApi,
  type AdminLocationDto,
  type AdminServiceDetailDto,
  type TranslationInputDto,
} from "@/lib/admin-api";
import { ConfirmDialog } from "./ConfirmDialog";
import { CheckboxField, Field, SelectInput, TextAreaInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

const DAYS_TR = ["Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"];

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

const emptyTrans = (locale: "tr" | "en"): TranslationInputDto => ({
  locale,
  name: "",
  slug: "",
  description: "",
  metaTitle: "",
  metaDescription: "",
});

function toModeIndex(mode: number | string): number {
  if (typeof mode === "number") return mode;
  if (mode === "Deposit") return 1;
  if (mode === "None") return 2;
  return 0;
}

function toDepositIndex(dep: number | string | null | undefined): number {
  if (typeof dep === "number") return dep;
  if (dep === "Percentage") return 1;
  return 0;
}

export function ServicesClient() {
  const { notify } = useToast();
  const [services, setServices] = useState<AdminServiceDetailDto[]>([]);
  const [locations, setLocations] = useState<AdminLocationDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [generating, setGenerating] = useState(false);

  const [selectedServiceId, setSelectedServiceId] = useState<string | null>(null);

  // Service Form Modal
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [localeTab, setLocaleTab] = useState<"tr" | "en">("tr");
  const [trTrans, setTrTrans] = useState<TranslationInputDto>(emptyTrans("tr"));
  const [enTrans, setEnTrans] = useState<TranslationInputDto>(emptyTrans("en"));
  const [locationId, setLocationId] = useState("");
  const [paymentMode, setPaymentMode] = useState(0);
  const [depositType, setDepositType] = useState(0);
  const [depositAmount, setDepositAmount] = useState("");
  const [price, setPrice] = useState("0");
  const [durationMinutes, setDurationMinutes] = useState("120");
  const [defaultCapacity, setDefaultCapacity] = useState("8");
  const [cancellationHours, setCancellationHours] = useState("24");
  const [requiresApproval, setRequiresApproval] = useState(false);
  const [isActive, setIsActive] = useState(true);
  const [sortOrder, setSortOrder] = useState("0");
  const [saving, setSaving] = useState(false);

  const [deleteTarget, setDeleteTarget] = useState<AdminServiceDetailDto | null>(null);
  const [deleting, setDeleting] = useState(false);

  // Rule & Exception forms
  const [ruleDay, setRuleDay] = useState("6");
  const [ruleStart, setRuleStart] = useState("14:00");
  const [ruleEnd, setRuleEnd] = useState("16:00");
  const [excDate, setExcDate] = useState("");
  const [excBlocked, setExcBlocked] = useState(true);
  const [excNote, setExcNote] = useState("");

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const [srvRes, locRes] = await Promise.all([adminApi.getServices(), adminApi.getLocations()]);
      setServices(srvRes);
      setLocations(locRes);
      if (!selectedServiceId && srvRes.length > 0) {
        setSelectedServiceId(srvRes[0].id);
      }
    } catch (err) {
      notify(err instanceof Error ? err.message : "Hizmetler alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [notify, selectedServiceId]);

  useEffect(() => {
    load();
  }, [load]);

  const openCreate = () => {
    setEditingId(null);
    setTrTrans(emptyTrans("tr"));
    setEnTrans(emptyTrans("en"));
    setLocationId(locations[0]?.id ?? "");
    setPaymentMode(0);
    setDepositType(0);
    setDepositAmount("");
    setPrice("1200");
    setDurationMinutes("120");
    setDefaultCapacity("8");
    setCancellationHours("24");
    setRequiresApproval(false);
    setIsActive(true);
    setSortOrder("0");
    setLocaleTab("tr");
    setModalOpen(true);
  };

  const openEdit = (s: AdminServiceDetailDto) => {
    setEditingId(s.id);
    const tr = s.translations.find((t) => t.locale === "tr");
    const en = s.translations.find((t) => t.locale === "en");
    setTrTrans(tr ? { ...emptyTrans("tr"), ...tr } : emptyTrans("tr"));
    setEnTrans(en ? { ...emptyTrans("en"), ...en } : emptyTrans("en"));
    setLocationId(s.locationId ?? "");
    setPaymentMode(toModeIndex(s.paymentMode));
    setDepositType(toDepositIndex(s.depositType));
    setDepositAmount(s.depositAmount ? String(s.depositAmount) : "");
    setPrice(String(s.price));
    setDurationMinutes(String(s.durationMinutes));
    setDefaultCapacity(String(s.defaultCapacity));
    setCancellationHours(String(s.cancellationHours));
    setRequiresApproval(s.requiresApproval);
    setIsActive(s.isActive);
    setSortOrder(String(s.sortOrder));
    setLocaleTab("tr");
    setModalOpen(true);
  };

  const currentTrans = localeTab === "tr" ? trTrans : enTrans;
  const setCurrentTrans = (patch: Partial<TranslationInputDto>) => {
    if (localeTab === "tr") setTrTrans((p) => ({ ...p, ...patch }));
    else setEnTrans((p) => ({ ...p, ...patch }));
  };

  const handleSaveService = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!trTrans.name.trim() || !trTrans.slug.trim()) {
      notify("Türkçe hizmet adı ve slug zorunludur.", "error");
      setLocaleTab("tr");
      return;
    }
    const translations: TranslationInputDto[] = [trTrans];
    if (enTrans.name.trim() && enTrans.slug.trim()) translations.push(enTrans);

    setSaving(true);
    try {
      const payload = {
        locationId: locationId || null,
        paymentMode,
        depositType: paymentMode === 1 ? depositType : null,
        depositAmount: paymentMode === 1 && depositAmount ? Number(depositAmount) : null,
        price: Number(price) || 0,
        requiresApproval,
        cancellationHours: Number(cancellationHours) || 24,
        defaultCapacity: Number(defaultCapacity) || 1,
        durationMinutes: Number(durationMinutes) || 60,
        isActive,
        sortOrder: Number(sortOrder) || 0,
        translations,
      };
      if (editingId) {
        await adminApi.updateService(editingId, payload);
        notify("Hizmet güncellendi.", "success");
      } else {
        const created = await adminApi.createService(payload);
        setSelectedServiceId(created.id);
        notify("Hizmet oluşturuldu.", "success");
      }
      setModalOpen(false);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Hizmet kaydedilemedi.", "error");
    } finally {
      setSaving(false);
    }
  };

  const handleDeleteService = async () => {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await adminApi.deleteService(deleteTarget.id);
      notify("Hizmet silindi.", "success");
      setDeleteTarget(null);
      if (selectedServiceId === deleteTarget.id) setSelectedServiceId(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Hizmet silinemedi.", "error");
    } finally {
      setDeleting(false);
    }
  };

  const handleGenerateSessions = async () => {
    setGenerating(true);
    try {
      const res = await adminApi.generateSessions();
      notify(`${res.created} yeni seans üretildi.`, "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Seanslar üretilemedi.", "error");
    } finally {
      setGenerating(false);
    }
  };

  const handleAddRule = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedServiceId) return;
    try {
      await adminApi.createAvailabilityRule({
        serviceId: selectedServiceId,
        dayOfWeek: Number(ruleDay),
        startTime: `${ruleStart}:00`,
        endTime: `${ruleEnd}:00`,
        isActive: true,
      });
      notify("Müsaitlik kuralı eklendi.", "success");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Kural eklenemedi.", "error");
    }
  };

  const handleAddException = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedServiceId || !excDate) return;
    try {
      await adminApi.createAvailabilityException({
        serviceId: selectedServiceId,
        exceptionDate: excDate,
        isBlocked: excBlocked,
        note: excNote.trim() || null,
      });
      setExcNote("");
      notify("İstisna eklendi.", "success");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "İstisna eklenemedi.", "error");
    }
  };

  const selectedService = services.find((s) => s.id === selectedServiceId) ?? null;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">Hizmetler &amp; Müsaitlik</h1>
          <p className="text-sm text-text-muted mt-1">
            Atölye hizmetlerini, haftalık kuralları, istisnaları yönetin ve seans üretin.
          </p>
        </div>
        <div className="flex items-center gap-2">
          <button
            type="button"
            disabled={generating}
            onClick={handleGenerateSessions}
            className="px-4 py-2 rounded-md border border-sage/50 bg-white text-primary text-sm font-medium hover:bg-surface disabled:opacity-50"
          >
            {generating ? "Üretiliyor..." : "Seansları Yeniden Üret"}
          </button>
          <button
            type="button"
            onClick={openCreate}
            className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark"
          >
            + Yeni Hizmet
          </button>
        </div>
      </div>

      {/* Hizmet Listesi */}
      <div className="overflow-x-auto rounded-xl border border-sage/30 bg-white/85 shadow-sm">
        <table className="w-full text-left text-sm">
          <thead className="border-b border-sage/30 bg-surface/60 text-xs uppercase text-text-muted">
            <tr>
              <th className="px-4 py-3">Hizmet</th>
              <th className="px-4 py-3">Süre / Kapasite</th>
              <th className="px-4 py-3">Fiyat / Ödeme</th>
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
            ) : (
              services.map((s) => {
                const trName = s.translations.find((t) => t.locale === "tr")?.name ?? "-";
                const isSelected = s.id === selectedServiceId;
                return (
                  <tr
                    key={s.id}
                    onClick={() => setSelectedServiceId(s.id)}
                    className={`cursor-pointer ${isSelected ? "bg-surface/60" : "hover:bg-surface/30"}`}
                  >
                    <td className="px-4 py-3 font-medium text-primary">{trName}</td>
                    <td className="px-4 py-3 text-xs text-text-muted">
                      {s.durationMinutes} dk · {s.defaultCapacity} kişi
                    </td>
                    <td className="px-4 py-3 text-xs">
                      {s.price} {s.currency} ({String(s.paymentMode)})
                    </td>
                    <td className="px-4 py-3">
                      <span
                        className={`px-2 py-0.5 rounded-full text-xs font-medium ${
                          s.isActive ? "bg-primary/15 text-primary" : "bg-surface text-text-muted"
                        }`}
                      >
                        {s.isActive ? "Aktif" : "Pasif"}
                      </span>
                    </td>
                    <td className="px-4 py-3 text-right space-x-2" onClick={(e) => e.stopPropagation()}>
                      <button
                        type="button"
                        onClick={() => openEdit(s)}
                        className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
                      >
                        Düzenle
                      </button>
                      <button
                        type="button"
                        onClick={() => setDeleteTarget(s)}
                        className="px-2.5 py-1 rounded border border-accent/40 text-xs text-accent-dark hover:bg-accent/10"
                      >
                        Sil
                      </button>
                    </td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>

      {/* Seçili Hizmet İçin Kurallar ve İstisnalar */}
      {selectedService && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-4">
            <h2 className="font-serif text-xl text-primary">
              Haftalık Müsaitlik Kuralları ({selectedService.translations.find((t) => t.locale === "tr")?.name})
            </h2>
            <ul className="divide-y divide-sage/20 text-sm">
              {selectedService.availabilityRules.length === 0 ? (
                <li className="py-2 text-xs text-text-muted">Kural tanımlı değil.</li>
              ) : (
                selectedService.availabilityRules.map((r) => (
                  <li key={r.id} className="py-2 flex items-center justify-between">
                    <span>
                      {typeof r.dayOfWeek === "number" ? DAYS_TR[r.dayOfWeek] : r.dayOfWeek} · {r.startTime.slice(0, 5)} - {r.endTime.slice(0, 5)}
                    </span>
                    <button
                      type="button"
                      onClick={async () => {
                        await adminApi.deleteAvailabilityRule(r.id);
                        notify("Kural silindi.", "success");
                        await load();
                      }}
                      className="text-xs text-accent-dark underline"
                    >
                      Sil
                    </button>
                  </li>
                ))
              )}
            </ul>
            <form onSubmit={handleAddRule} className="grid grid-cols-4 gap-2 pt-2 border-t border-sage/20 items-end">
              <Field label="Gün">
                <SelectInput value={ruleDay} onChange={(e) => setRuleDay(e.target.value)}>
                  {DAYS_TR.map((d, idx) => (
                    <option key={d} value={idx}>
                      {d}
                    </option>
                  ))}
                </SelectInput>
              </Field>
              <Field label="Başlangıç">
                <TextInput type="time" value={ruleStart} onChange={(e) => setRuleStart(e.target.value)} />
              </Field>
              <Field label="Bitiş">
                <TextInput type="time" value={ruleEnd} onChange={(e) => setRuleEnd(e.target.value)} />
              </Field>
              <button
                type="submit"
                className="px-3 py-2 rounded-md bg-primary text-white text-xs font-medium h-[38px]"
              >
                Ekle
              </button>
            </form>
          </section>

          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-4">
            <h2 className="font-serif text-xl text-primary">İstisnalar (Tatil / Kapalı Gün)</h2>
            <ul className="divide-y divide-sage/20 text-sm">
              {selectedService.availabilityExceptions.length === 0 ? (
                <li className="py-2 text-xs text-text-muted">İstisna tanımlı değil.</li>
              ) : (
                selectedService.availabilityExceptions.map((ex) => (
                  <li key={ex.id} className="py-2 flex items-center justify-between">
                    <span>
                      {ex.exceptionDate} · {ex.isBlocked ? "Kapalı" : "Açık"} {ex.note ? `(${ex.note})` : ""}
                    </span>
                    <button
                      type="button"
                      onClick={async () => {
                        await adminApi.deleteAvailabilityException(ex.id);
                        notify("İstisna silindi.", "success");
                        await load();
                      }}
                      className="text-xs text-accent-dark underline"
                    >
                      Sil
                    </button>
                  </li>
                ))
              )}
            </ul>
            <form onSubmit={handleAddException} className="grid grid-cols-3 gap-2 pt-2 border-t border-sage/20 items-end">
              <Field label="Tarih" required>
                <TextInput type="date" value={excDate} onChange={(e) => setExcDate(e.target.value)} required />
              </Field>
              <Field label="Not">
                <TextInput value={excNote} onChange={(e) => setExcNote(e.target.value)} placeholder="Resmi tatil" />
              </Field>
              <div className="flex items-center gap-2">
                <CheckboxField label="Kapalı" checked={excBlocked} onChange={setExcBlocked} />
                <button
                  type="submit"
                  className="px-3 py-2 rounded-md bg-secondary text-white text-xs font-medium h-[38px]"
                >
                  Ekle
                </button>
              </div>
            </form>
          </section>
        </div>
      )}

      {/* Hizmet Form Modal */}
      {modalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleSaveService}
            className="w-full max-w-2xl rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4 max-h-[90vh] overflow-y-auto"
          >
            <div className="flex items-center justify-between">
              <h3 className="font-serif text-xl text-primary">
                {editingId ? "Hizmet Düzenle" : "Yeni Hizmet"}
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

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <Field label={`Ad (${localeTab.toUpperCase()})`} required={localeTab === "tr"}>
                <TextInput
                  value={currentTrans.name}
                  onChange={(e) => {
                    const name = e.target.value;
                    setCurrentTrans({
                      name,
                      slug: currentTrans.slug ? currentTrans.slug : slugify(name),
                    });
                  }}
                />
              </Field>
              <Field label={`Slug (${localeTab.toUpperCase()})`} required={localeTab === "tr"}>
                <TextInput value={currentTrans.slug} onChange={(e) => setCurrentTrans({ slug: e.target.value })} />
              </Field>
            </div>
            <Field label={`Açıklama (${localeTab.toUpperCase()})`}>
              <TextAreaInput
                rows={2}
                value={currentTrans.description ?? ""}
                onChange={(e) => setCurrentTrans({ description: e.target.value })}
              />
            </Field>

            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
              <Field label="Mekân">
                <SelectInput value={locationId} onChange={(e) => setLocationId(e.target.value)}>
                  <option value="">Seçiniz</option>
                  {locations.map((l) => (
                    <option key={l.id} value={l.id}>
                      {l.name}
                    </option>
                  ))}
                </SelectInput>
              </Field>
              <Field label="Fiyat (TRY)" required>
                <TextInput type="number" step="0.01" value={price} onChange={(e) => setPrice(e.target.value)} />
              </Field>
              <Field label="Süre (dk)" required>
                <TextInput type="number" value={durationMinutes} onChange={(e) => setDurationMinutes(e.target.value)} />
              </Field>
              <Field label="Kapasite" required>
                <TextInput type="number" value={defaultCapacity} onChange={(e) => setDefaultCapacity(e.target.value)} />
              </Field>
            </div>

            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
              <Field label="Ödeme Modu">
                <SelectInput value={String(paymentMode)} onChange={(e) => setPaymentMode(Number(e.target.value))}>
                  <option value="0">Tam Ödeme (Full)</option>
                  <option value="1">Kapora (Deposit)</option>
                  <option value="2">Ücretsiz / Yerinde (None)</option>
                </SelectInput>
              </Field>
              {paymentMode === 1 && (
                <>
                  <Field label="Kapora Tipi">
                    <SelectInput value={String(depositType)} onChange={(e) => setDepositType(Number(e.target.value))}>
                      <option value="0">Sabit (TRY)</option>
                      <option value="1">Yüzde (%)</option>
                    </SelectInput>
                  </Field>
                  <Field label="Kapora Tutarı">
                    <TextInput type="number" step="0.01" value={depositAmount} onChange={(e) => setDepositAmount(e.target.value)} />
                  </Field>
                </>
              )}
              <Field label="İptal Süresi (Saat)">
                <TextInput type="number" value={cancellationHours} onChange={(e) => setCancellationHours(e.target.value)} />
              </Field>
            </div>

            <div className="flex flex-wrap gap-6 pt-2">
              <CheckboxField label="Yönetici Onayı Gerekli" checked={requiresApproval} onChange={setRequiresApproval} />
              <CheckboxField label="Aktif" checked={isActive} onChange={setIsActive} />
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
        title="Hizmeti Sil"
        description="Bu hizmet pasife alınarak silinecektir. Onaylıyor musunuz?"
        confirmLabel="Evet, Sil"
        busy={deleting}
        onConfirm={handleDeleteService}
        onCancel={() => setDeleteTarget(null)}
      />
    </div>
  );
}
