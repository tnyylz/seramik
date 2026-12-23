"use client";

import React, { useCallback, useEffect, useState } from "react";
import {
  adminApi,
  type AdminBookingDto,
  type AdminLocationDto,
  type AdminServiceDetailDto,
  type AdminSessionDto,
} from "@/lib/admin-api";
import { ConfirmDialog } from "./ConfirmDialog";
import { Field, SelectInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

export function SessionsCalendarClient() {
  const { notify } = useToast();
  const [view, setView] = useState<"week" | "month">("week");
  const [anchorDate, setAnchorDate] = useState(() => new Date());
  const [serviceFilter, setServiceFilter] = useState("");
  const [services, setServices] = useState<AdminServiceDetailDto[]>([]);
  const [locations, setLocations] = useState<AdminLocationDto[]>([]);
  const [sessions, setSessions] = useState<AdminSessionDto[]>([]);
  const [loading, setLoading] = useState(true);

  // Selected session modal
  const [selectedSession, setSelectedSession] = useState<AdminSessionDto | null>(null);
  const [participants, setParticipants] = useState<AdminBookingDto[]>([]);
  const [loadingParticipants, setLoadingParticipants] = useState(false);
  const [cancelReason, setCancelReason] = useState("");
  const [confirmCancel, setConfirmCancel] = useState(false);
  const [cancelling, setCancelling] = useState(false);

  // Create custom session modal
  const [createOpen, setCreateOpen] = useState(false);
  const [cServiceId, setCServiceId] = useState("");
  const [cLocationId, setCLocationId] = useState("");
  const [cDate, setCDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [cStartTime, setCStartTime] = useState("14:00");
  const [cEndTime, setCEndTime] = useState("16:00");
  const [cCapacity, setCCapacity] = useState("");
  const [createError, setCreateError] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);

  const getRange = useCallback(() => {
    const start = new Date(anchorDate);
    if (view === "week") {
      const day = start.getDay();
      const diff = day === 0 ? -6 : 1 - day;
      start.setDate(start.getDate() + diff);
      start.setHours(0, 0, 0, 0);
      const end = new Date(start);
      end.setDate(end.getDate() + 6);
      end.setHours(23, 59, 59, 999);
      return { start, end };
    } else {
      start.setDate(1);
      start.setHours(0, 0, 0, 0);
      const end = new Date(start.getFullYear(), start.getMonth() + 1, 0, 23, 59, 59, 999);
      return { start, end };
    }
  }, [anchorDate, view]);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const { start, end } = getRange();
      const [sessRes, srvRes, locRes] = await Promise.all([
        adminApi.getSessions({
          serviceId: serviceFilter || undefined,
          from: start.toISOString(),
          to: end.toISOString(),
        }),
        adminApi.getServices(),
        adminApi.getLocations(),
      ]);
      setSessions(sessRes);
      setServices(srvRes);
      setLocations(locRes);
      if (!cServiceId && srvRes.length > 0) setCServiceId(srvRes[0].id);
    } catch (err) {
      notify(err instanceof Error ? err.message : "Seanslar alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [getRange, serviceFilter, notify, cServiceId]);

  useEffect(() => {
    load();
  }, [load]);

  const shiftRange = (dir: -1 | 1) => {
    const next = new Date(anchorDate);
    if (view === "week") next.setDate(next.getDate() + dir * 7);
    else next.setMonth(next.getMonth() + dir);
    setAnchorDate(next);
  };

  const openSessionDetail = async (s: AdminSessionDto) => {
    setSelectedSession(s);
    setCancelReason("");
    setLoadingParticipants(true);
    try {
      setParticipants(await adminApi.getSessionBookings(s.id));
    } catch {
      setParticipants([]);
    } finally {
      setLoadingParticipants(false);
    }
  };

  const handleCancelSession = async () => {
    if (!selectedSession) return;
    setCancelling(true);
    try {
      await adminApi.cancelSession(selectedSession.id, cancelReason.trim() || undefined);
      notify("Seans iptal edildi; katılımcılara e-posta ve iade talepleri oluşturuldu.", "success");
      setConfirmCancel(false);
      setSelectedSession(null);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Seans iptal edilemedi.", "error");
    } finally {
      setCancelling(false);
    }
  };

  const handleCreateCustomSession = async (e: React.FormEvent) => {
    e.preventDefault();
    setCreateError(null);
    setCreating(true);
    try {
      const startsAt = new Date(`${cDate}T${cStartTime}:00`).toISOString();
      const endsAt = new Date(`${cDate}T${cEndTime}:00`).toISOString();
      await adminApi.createCustomSession({
        serviceId: cServiceId,
        locationId: cLocationId || null,
        startsAt,
        endsAt,
        capacity: cCapacity ? Number(cCapacity) : null,
      });
      notify("Özel seans eklendi.", "success");
      setCreateOpen(false);
      await load();
    } catch (err) {
      const msg = err instanceof Error ? err.message : "Seans oluşturulamadı.";
      setCreateError(msg);
      notify(msg, "error");
    } finally {
      setCreating(false);
    }
  };

  const { start, end } = getRange();
  const days: Date[] = [];
  for (let d = new Date(start); d <= end; d.setDate(d.getDate() + 1)) {
    days.push(new Date(d));
  }

  const serviceNameMap = new Map(
    services.map((s) => [s.id, s.translations.find((t) => t.locale === "tr")?.name ?? "Hizmet"])
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">Seans Takvimi</h1>
          <p className="text-sm text-text-muted mt-1">
            Haftalık/aylık seans doluluğunu inceleyin, özel seans ekleyin veya seans iptal edin.
          </p>
        </div>
        <button
          type="button"
          onClick={() => {
            setCreateError(null);
            setCreateOpen(true);
          }}
          className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark"
        >
          + Özel Seans Ekle
        </button>
      </div>

      {/* Kontroller */}
      <div className="flex flex-wrap items-center justify-between gap-3 bg-white/85 border border-sage/30 rounded-xl p-3">
        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={() => shiftRange(-1)}
            className="px-3 py-1.5 rounded border border-sage/40 text-xs hover:bg-surface"
          >
            ← Önceki
          </button>
          <button
            type="button"
            onClick={() => setAnchorDate(new Date())}
            className="px-3 py-1.5 rounded border border-sage/40 text-xs hover:bg-surface"
          >
            Bugün
          </button>
          <button
            type="button"
            onClick={() => shiftRange(1)}
            className="px-3 py-1.5 rounded border border-sage/40 text-xs hover:bg-surface"
          >
            Sonraki →
          </button>
          <span className="text-sm font-medium text-primary ml-2">
            {new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium" }).format(start)} –{" "}
            {new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium" }).format(end)}
          </span>
        </div>

        <div className="flex items-center gap-3">
          <select
            value={serviceFilter}
            onChange={(e) => setServiceFilter(e.target.value)}
            className="rounded-md border border-sage/50 bg-white px-2.5 py-1.5 text-sm"
          >
            <option value="">Tüm Hizmetler</option>
            {services.map((s) => (
              <option key={s.id} value={s.id}>
                {s.translations.find((t) => t.locale === "tr")?.name ?? "-"}
              </option>
            ))}
          </select>
          <div className="flex rounded-md border border-sage/40 overflow-hidden text-xs font-medium">
            <button
              type="button"
              onClick={() => setView("week")}
              className={`px-3 py-1.5 ${view === "week" ? "bg-primary text-white" : "bg-white"}`}
            >
              Hafta
            </button>
            <button
              type="button"
              onClick={() => setView("month")}
              className={`px-3 py-1.5 ${view === "month" ? "bg-primary text-white" : "bg-white"}`}
            >
              Ay
            </button>
          </div>
        </div>
      </div>

      {/* Takvim Grid */}
      {loading ? (
        <div className="text-sm text-text-muted py-12">Takvim yükleniyor...</div>
      ) : (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-7 gap-3">
          {days.map((day) => {
            const dayStr = day.toDateString();
            const daySessions = sessions.filter((s) => new Date(s.startsAt).toDateString() === dayStr);
            return (
              <div
                key={dayStr}
                className="rounded-xl border border-sage/30 bg-white/85 p-3 min-h-[140px] space-y-2"
              >
                <div className="text-xs font-semibold text-primary border-b border-sage/20 pb-1">
                  {new Intl.DateTimeFormat("tr-TR", { weekday: "short", day: "numeric", month: "short" }).format(day)}
                </div>
                {daySessions.length === 0 ? (
                  <div className="text-[11px] text-text-muted">Seans yok</div>
                ) : (
                  <div className="space-y-1.5">
                    {daySessions.map((s) => (
                      <button
                        key={s.id}
                        type="button"
                        onClick={() => openSessionDetail(s)}
                        className={`w-full text-left rounded-md p-2 text-xs border transition-colors ${
                          s.isActive
                            ? "bg-surface/60 border-sage/40 hover:bg-surface"
                            : "bg-accent/10 border-accent/30 text-text-muted line-through"
                        }`}
                      >
                        <div className="font-medium text-primary truncate">
                          {serviceNameMap.get(s.serviceId) ?? "Hizmet"}
                        </div>
                        <div className="text-[11px] text-text-muted">
                          {new Intl.DateTimeFormat("tr-TR", { hour: "2-digit", minute: "2-digit" }).format(
                            new Date(s.startsAt)
                          )}{" "}
                          · {s.bookedCount}/{s.capacity}
                        </div>
                      </button>
                    ))}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      )}

      {/* Seans Detay Modalı */}
      {selectedSession && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-lg rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4 max-h-[85vh] overflow-y-auto">
            <div className="flex items-center justify-between">
              <h3 className="font-serif text-xl text-primary">
                {serviceNameMap.get(selectedSession.serviceId) ?? "Seans Detayı"}
              </h3>
              <button
                type="button"
                onClick={() => setSelectedSession(null)}
                className="text-sm text-text-muted hover:text-text"
              >
                ✕
              </button>
            </div>
            <div className="text-xs text-text-muted space-y-1">
              <div>
                Tarih:{" "}
                {new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium", timeStyle: "short" }).format(
                  new Date(selectedSession.startsAt)
                )}
              </div>
              <div>
                Doluluk: <strong>{selectedSession.bookedCount}</strong> / {selectedSession.capacity} ·{" "}
                {selectedSession.locationName ?? "Mekân belirtilmemiş"}
              </div>
            </div>

            <div className="space-y-2">
              <h4 className="text-xs font-semibold uppercase text-text-muted">Katılımcılar</h4>
              {loadingParticipants ? (
                <div className="text-xs text-text-muted">Yükleniyor...</div>
              ) : participants.length === 0 ? (
                <div className="text-xs text-text-muted">Henüz katılımcı yok.</div>
              ) : (
                <ul className="divide-y divide-sage/20 text-xs">
                  {participants.map((b) => (
                    <li key={b.id} className="py-2 flex items-center justify-between">
                      <div>
                        <div className="font-medium text-text">
                          {b.contactName} ({b.partySize} kişi)
                        </div>
                        <div className="text-text-muted">
                          {b.referenceCode} · {b.contactEmail}
                        </div>
                      </div>
                      <span className="px-2 py-0.5 rounded bg-surface text-primary">{String(b.status)}</span>
                    </li>
                  ))}
                </ul>
              )}
            </div>

            {selectedSession.isActive && (
              <div className="pt-3 border-t border-sage/20 space-y-3">
                <Field label="Seans İptal Nedeni">
                  <TextInput
                    value={cancelReason}
                    onChange={(e) => setCancelReason(e.target.value)}
                    placeholder="Örn: Eğitmen rahatsızlığı"
                  />
                </Field>
                <button
                  type="button"
                  onClick={() => setConfirmCancel(true)}
                  className="w-full py-2 rounded-md bg-accent-dark text-white text-sm font-medium hover:bg-accent"
                >
                  Seansı İptal Et
                </button>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Özel Seans Ekle Modalı */}
      {createOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleCreateCustomSession}
            className="w-full max-w-md rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4"
          >
            <h3 className="font-serif text-xl text-primary">Özel Seans Ekle</h3>
            {createError && (
              <div className="rounded-md bg-accent/15 border border-accent/40 px-3 py-2 text-xs text-accent-dark">
                {createError}
              </div>
            )}
            <Field label="Hizmet" required>
              <SelectInput value={cServiceId} onChange={(e) => setCServiceId(e.target.value)} required>
                {services.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.translations.find((t) => t.locale === "tr")?.name ?? "-"}
                  </option>
                ))}
              </SelectInput>
            </Field>
            <Field label="Mekân">
              <SelectInput value={cLocationId} onChange={(e) => setCLocationId(e.target.value)}>
                <option value="">Hizmet varsayılanı</option>
                {locations.map((l) => (
                  <option key={l.id} value={l.id}>
                    {l.name}
                  </option>
                ))}
              </SelectInput>
            </Field>
            <Field label="Tarih" required>
              <TextInput type="date" value={cDate} onChange={(e) => setCDate(e.target.value)} required />
            </Field>
            <div className="grid grid-cols-2 gap-3">
              <Field label="Başlangıç" required>
                <TextInput type="time" value={cStartTime} onChange={(e) => setCStartTime(e.target.value)} required />
              </Field>
              <Field label="Bitiş" required>
                <TextInput type="time" value={cEndTime} onChange={(e) => setCEndTime(e.target.value)} required />
              </Field>
            </div>
            <Field label="Kapasite (Opsiyonel)">
              <TextInput type="number" min="1" value={cCapacity} onChange={(e) => setCCapacity(e.target.value)} />
            </Field>
            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                disabled={creating}
                onClick={() => setCreateOpen(false)}
                className="px-4 py-2 rounded-md border border-sage/50 text-sm hover:bg-surface"
              >
                Vazgeç
              </button>
              <button
                type="submit"
                disabled={creating}
                className="px-4 py-2 rounded-md bg-primary text-white text-sm font-medium hover:bg-primary-light disabled:opacity-50"
              >
                {creating ? "Ekleniyor..." : "Oluştur"}
              </button>
            </div>
          </form>
        </div>
      )}

      <ConfirmDialog
        open={confirmCancel}
        title="Seansı İptal Et"
        description="Bu seans iptal edilecek, tüm katılımcıların randevusu iptal edilip e-posta gönderilecek ve ödenmiş randevular için iade talebi açılacaktır."
        confirmLabel="Evet, Seansı İptal Et"
        busy={cancelling}
        onConfirm={handleCancelSession}
        onCancel={() => setConfirmCancel(false)}
      />
    </div>
  );
}
