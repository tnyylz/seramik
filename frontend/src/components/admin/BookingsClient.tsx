"use client";

import React, { useCallback, useEffect, useState } from "react";
import {
  adminApi,
  type AdminBookingDto,
  type AdminServiceDetailDto,
} from "@/lib/admin-api";
import { Field, TextAreaInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

const BOOKING_STATUSES = [
  "PendingPayment",
  "PendingApproval",
  "Confirmed",
  "CancelledByUser",
  "CancelledByAdmin",
  "NoShow",
  "Completed",
];

export function BookingsClient() {
  const { notify } = useToast();
  const [items, setItems] = useState<AdminBookingDto[]>([]);
  const [services, setServices] = useState<AdminServiceDetailDto[]>([]);
  const [status, setStatus] = useState("");
  const [serviceId, setServiceId] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [loading, setLoading] = useState(true);

  const [selected, setSelected] = useState<AdminBookingDto | null>(null);
  const [reason, setReason] = useState("");
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const [bRes, sRes] = await Promise.all([
        adminApi.getBookings({
          status: status || undefined,
          serviceId: serviceId || undefined,
          from: from ? new Date(from).toISOString() : undefined,
          to: to ? new Date(`${to}T23:59:59`).toISOString() : undefined,
        }),
        adminApi.getServices(),
      ]);
      setItems(bRes);
      setServices(sRes);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Randevular alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [status, serviceId, from, to, notify]);

  useEffect(() => {
    load();
  }, [load]);

  const runAction = async (fn: () => Promise<AdminBookingDto>, successMsg: string) => {
    setBusy(true);
    try {
      const updated = await fn();
      setSelected(updated);
      setReason("");
      notify(successMsg, "success");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "İşlem başarısız oldu.", "error");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl text-primary">Randevular</h1>
        <p className="text-sm text-text-muted mt-1">
          Randevu taleplerini onaylayın, reddedin, katılım durumunu işaretleyin veya iptal edin.
        </p>
      </div>

      {/* Filtreler */}
      <div className="flex flex-wrap items-center gap-3 bg-white/85 border border-sage/30 rounded-xl p-3">
        <select
          value={status}
          onChange={(e) => setStatus(e.target.value)}
          className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
        >
          <option value="">Tüm Durumlar</option>
          {BOOKING_STATUSES.map((s) => (
            <option key={s} value={s}>
              {s}
            </option>
          ))}
        </select>
        <select
          value={serviceId}
          onChange={(e) => setServiceId(e.target.value)}
          className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
        >
          <option value="">Tüm Hizmetler</option>
          {services.map((s) => (
            <option key={s.id} value={s.id}>
              {s.translations.find((t) => t.locale === "tr")?.name ?? "-"}
            </option>
          ))}
        </select>
        <input
          type="date"
          value={from}
          onChange={(e) => setFrom(e.target.value)}
          className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
        />
        <input
          type="date"
          value={to}
          onChange={(e) => setTo(e.target.value)}
          className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
        />
      </div>

      {/* Liste */}
      <div className="overflow-x-auto rounded-xl border border-sage/30 bg-white/85 shadow-sm">
        <table className="w-full text-left text-sm">
          <thead className="border-b border-sage/30 bg-surface/60 text-xs uppercase text-text-muted">
            <tr>
              <th className="px-4 py-3">Referans</th>
              <th className="px-4 py-3">Katılımcı</th>
              <th className="px-4 py-3">Hizmet / Seans</th>
              <th className="px-4 py-3">Kişi / Tutar</th>
              <th className="px-4 py-3">Durum</th>
              <th className="px-4 py-3 text-right">İşlem</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-sage/20">
            {loading ? (
              <tr>
                <td colSpan={6} className="px-4 py-8 text-center text-text-muted">
                  Yükleniyor...
                </td>
              </tr>
            ) : items.length === 0 ? (
              <tr>
                <td colSpan={6} className="px-4 py-8 text-center text-text-muted">
                  Randevu bulunamadı.
                </td>
              </tr>
            ) : (
              items.map((b) => (
                <tr key={b.id} className="hover:bg-surface/30">
                  <td className="px-4 py-3 font-mono text-xs text-primary">{b.referenceCode}</td>
                  <td className="px-4 py-3">
                    <div className="font-medium text-text">{b.contactName}</div>
                    <div className="text-xs text-text-muted">{b.contactEmail}</div>
                  </td>
                  <td className="px-4 py-3">
                    <div className="font-medium">{b.serviceName}</div>
                    <div className="text-xs text-text-muted">
                      {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short", timeStyle: "short" }).format(
                        new Date(b.startsAt)
                      )}
                    </div>
                  </td>
                  <td className="px-4 py-3 text-xs">
                    {b.partySize} kişi · {b.priceSnapshot} {b.currency}
                  </td>
                  <td className="px-4 py-3">
                    <span className="px-2 py-0.5 rounded-full text-xs font-medium bg-surface text-primary">
                      {String(b.status)}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-right">
                    <button
                      type="button"
                      onClick={() => {
                        setSelected(b);
                        setReason("");
                        setNote("");
                      }}
                      className="px-2.5 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
                    >
                      Detay / İşlem
                    </button>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      {/* Detay Modalı */}
      {selected && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-lg rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4 max-h-[90vh] overflow-y-auto">
            <div className="flex items-center justify-between">
              <h3 className="font-serif text-xl text-primary">Randevu #{selected.referenceCode}</h3>
              <button
                type="button"
                onClick={() => setSelected(null)}
                className="text-sm text-text-muted hover:text-text"
              >
                ✕
              </button>
            </div>
            <div className="text-xs space-y-1 text-text-muted">
              <div>
                <strong>{selected.serviceName}</strong> ·{" "}
                {new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium", timeStyle: "short" }).format(
                  new Date(selected.startsAt)
                )}
              </div>
              <div>
                Katılımcı: {selected.contactName} ({selected.contactEmail}, {selected.contactPhone})
              </div>
              <div>
                Durum: <strong>{String(selected.status)}</strong> · Kişi: {selected.partySize}
              </div>
              {selected.notes && (
                <div className="bg-white/80 rounded p-2 text-text whitespace-pre-wrap mt-2">
                  Notlar: {selected.notes}
                </div>
              )}
            </div>

            <div className="space-y-2 pt-2 border-t border-sage/20">
              <Field label="Ret / İptal Nedeni (Opsiyonel)">
                <TextInput value={reason} onChange={(e) => setReason(e.target.value)} />
              </Field>
              <div className="flex flex-wrap gap-2">
                {String(selected.status) === "PendingApproval" && (
                  <>
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() => runAction(() => adminApi.approveBooking(selected.id), "Randevu onaylandı.")}
                      className="px-3 py-1.5 rounded bg-primary text-white text-xs font-medium"
                    >
                      Onayla
                    </button>
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() => runAction(() => adminApi.rejectBooking(selected.id, reason), "Randevu reddedildi.")}
                      className="px-3 py-1.5 rounded bg-accent-dark text-white text-xs font-medium"
                    >
                      Reddet
                    </button>
                  </>
                )}
                {String(selected.status) === "Confirmed" && (
                  <>
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() => runAction(() => adminApi.markBookingCompleted(selected.id), "Tamamlandı işaretlendi.")}
                      className="px-3 py-1.5 rounded bg-primary text-white text-xs font-medium"
                    >
                      Tamamlandı
                    </button>
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() => runAction(() => adminApi.markBookingNoShow(selected.id), "No-Show işaretlendi.")}
                      className="px-3 py-1.5 rounded bg-secondary text-white text-xs font-medium"
                    >
                      No-Show
                    </button>
                  </>
                )}
                {!["CancelledByUser", "CancelledByAdmin", "Completed", "NoShow"].includes(String(selected.status)) && (
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => runAction(() => adminApi.cancelBooking(selected.id, reason), "Randevu iptal edildi.")}
                    className="px-3 py-1.5 rounded border border-accent/50 text-accent-dark text-xs font-medium"
                  >
                    Admin İptali
                  </button>
                )}
              </div>
            </div>

            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (!note.trim()) return;
                runAction(async () => {
                  const res = await adminApi.addBookingNote(selected.id, note.trim());
                  setNote("");
                  return res;
                }, "İç not eklendi.");
              }}
              className="space-y-2 pt-2 border-t border-sage/20"
            >
              <Field label="İç Not Ekle">
                <TextAreaInput rows={2} value={note} onChange={(e) => setNote(e.target.value)} />
              </Field>
              <button
                type="submit"
                disabled={busy}
                className="px-3 py-1.5 rounded border border-sage/50 text-xs text-primary hover:bg-surface"
              >
                Not Kaydet
              </button>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
