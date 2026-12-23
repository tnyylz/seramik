"use client";

import React, { useCallback, useEffect, useState } from "react";
import { Link } from "@/i18n/routing";
import { adminApi, type AdminCustomOrderDetailDto } from "@/lib/admin-api";
import { Field, SelectInput, TextAreaInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

const STATUS_TRANSITIONS: Record<string, string[]> = {
  PendingReview: ["UnderReview", "Cancelled"],
  UnderReview: ["QuoteSent", "Cancelled"],
  QuoteSent: ["Cancelled"],
  QuoteApproved: ["Paid", "Cancelled"],
  Paid: ["InProduction", "Cancelled"],
  InProduction: ["ReadyToShip", "Cancelled"],
  ReadyToShip: ["Shipped"],
  Shipped: ["Completed"],
};

function formatTry(val: number) {
  return new Intl.NumberFormat("tr-TR", {
    style: "currency",
    currency: "TRY",
    maximumFractionDigits: 2,
  }).format(val);
}

export function CustomOrderDetailClient({ id }: { id: string }) {
  const { notify } = useToast();
  const [item, setItem] = useState<AdminCustomOrderDetailDto | null>(null);
  const [loading, setLoading] = useState(true);

  const [newStatus, setNewStatus] = useState("");
  const [statusNote, setStatusNote] = useState("");
  const [busyStatus, setBusyStatus] = useState(false);

  const [amount, setAmount] = useState("");
  const [days, setDays] = useState("14");
  const [validUntil, setValidUntil] = useState(() => {
    const d = new Date();
    d.setDate(d.getDate() + 7);
    return d.toISOString().slice(0, 10);
  });
  const [quoteNote, setQuoteNote] = useState("");
  const [busyQuote, setBusyQuote] = useState(false);

  const [adminNote, setAdminNote] = useState("");
  const [busyNote, setBusyNote] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getCustomOrder(id);
      setItem(res);
      const opts = STATUS_TRANSITIONS[String(res.status)] ?? [];
      setNewStatus(opts[0] ?? "");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Özel sipariş detayı alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [id, notify]);

  useEffect(() => {
    load();
  }, [load]);

  const handleStatus = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newStatus) return;
    setBusyStatus(true);
    try {
      const updated = await adminApi.changeCustomOrderStatus(id, {
        newStatus,
        note: statusNote.trim() || undefined,
      });
      setItem(updated);
      setStatusNote("");
      setNewStatus((STATUS_TRANSITIONS[String(updated.status)] ?? [])[0] ?? "");
      notify("Durum güncellendi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Durum güncellenemedi.", "error");
    } finally {
      setBusyStatus(false);
    }
  };

  const handleQuote = async (e: React.FormEvent, isRevision: boolean) => {
    e.preventDefault();
    setBusyQuote(true);
    try {
      const payload = {
        amount: Number(amount),
        estimatedProductionDays: Number(days),
        validUntil: new Date(`${validUntil}T23:59:59Z`).toISOString(),
        note: quoteNote.trim() || undefined,
      };
      const updated = isRevision
        ? await adminApi.reviseCustomOrderQuote(id, payload)
        : await adminApi.createCustomOrderQuote(id, payload);
      setItem(updated);
      setQuoteNote("");
      notify(isRevision ? "Teklif revize edildi." : "Teklif gönderildi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Teklif işlemi başarısız.", "error");
    } finally {
      setBusyQuote(false);
    }
  };

  const handleAddNote = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!adminNote.trim()) return;
    setBusyNote(true);
    try {
      const updated = await adminApi.addCustomOrderNote(id, adminNote.trim());
      setItem(updated);
      setAdminNote("");
      notify("İç not kaydedildi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Not kaydedilemedi.", "error");
    } finally {
      setBusyNote(false);
    }
  };

  if (loading) return <div className="text-sm text-text-muted py-12">Yükleniyor...</div>;
  if (!item) return <div className="text-sm text-accent-dark py-12">Talep bulunamadı.</div>;

  const validNext = STATUS_TRANSITIONS[String(item.status)] ?? [];
  const hasQuotes = item.quotes.length > 0;

  return (
    <div className="space-y-6">
      <div>
        <Link href="/admin/ozel-siparisler" className="text-xs text-secondary hover:underline">
          ← Özel Siparişlere Dön
        </Link>
        <h1 className="font-serif text-3xl text-primary mt-1">Talep #{item.requestNumber}</h1>
        <p className="text-xs text-text-muted mt-1">
          Durum: <strong>{String(item.status)}</strong> · Müşteri:{" "}
          {item.customerName ?? "-"} ({item.customerEmail ?? "-"})
        </p>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="lg:col-span-2 space-y-6">
          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
            <h2 className="font-serif text-xl text-primary">Talep Detayı</h2>
            <p className="text-sm text-text whitespace-pre-wrap">{item.description}</p>
            <div className="text-xs text-text-muted flex flex-wrap gap-4 pt-2">
              {item.desiredDate && <span>Hedef Tarih: {item.desiredDate}</span>}
              {(item.budgetMin || item.budgetMax) && (
                <span>
                  Bütçe: {item.budgetMin ?? "?"} - {item.budgetMax ?? "?"} {item.currency}
                </span>
              )}
              {item.adminNote && <span>İç Not: {item.adminNote}</span>}
            </div>
          </section>

          {/* Ekler */}
          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
            <h2 className="font-serif text-xl text-primary">Ekler ({item.attachments.length})</h2>
            {item.attachments.length === 0 ? (
              <p className="text-xs text-text-muted">Ek dosya yok.</p>
            ) : (
              <ul className="divide-y divide-sage/20 text-sm">
                {item.attachments.map((att) => (
                  <li key={att.id} className="py-2 flex items-center justify-between gap-3">
                    <span className="truncate">{att.originalFileName}</span>
                    <a
                      href={`/api/v1/custom-orders/${item.id}/attachments/${att.id}`}
                      target="_blank"
                      rel="noreferrer"
                      className="px-3 py-1 rounded border border-sage/50 text-xs text-primary hover:bg-surface shrink-0"
                    >
                      İndir / Görüntüle
                    </a>
                  </li>
                ))}
              </ul>
            )}
          </section>

          {/* Teklifler */}
          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
            <h2 className="font-serif text-xl text-primary">Teklifler ({item.quotes.length})</h2>
            {item.quotes.length === 0 ? (
              <p className="text-xs text-text-muted">Henüz teklif oluşturulmadı.</p>
            ) : (
              <div className="space-y-2">
                {item.quotes.map((q) => (
                  <div key={q.id} className="rounded-lg border border-sage/20 p-3 text-xs space-y-1">
                    <div className="flex items-center justify-between font-medium text-primary">
                      <span>
                        {q.quoteNumber} · {formatTry(q.amount)}
                      </span>
                      <span>{String(q.status)}</span>
                    </div>
                    <div className="text-text-muted">
                      Süre: {q.estimatedProductionDays} gün · Geçerlilik:{" "}
                      {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short" }).format(new Date(q.validUntil))}
                    </div>
                    {q.note && <div>{q.note}</div>}
                  </div>
                ))}
              </div>
            )}
          </section>

          {/* Durum Geçmişi */}
          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
            <h2 className="font-serif text-xl text-primary">Durum Geçmişi</h2>
            <ul className="divide-y divide-sage/20 text-xs">
              {item.statusHistory.map((h) => (
                <li key={h.id} className="py-2 flex items-start justify-between gap-3">
                  <div>
                    <span className="font-medium text-primary">
                      {String(h.fromStatus)} → {String(h.toStatus)}
                    </span>
                    {h.note && <div className="text-text-muted mt-0.5">{h.note}</div>}
                  </div>
                  <span className="text-text-muted">
                    {new Intl.DateTimeFormat("tr-TR", { dateStyle: "short", timeStyle: "short" }).format(
                      new Date(h.createdAt)
                    )}
                  </span>
                </li>
              ))}
            </ul>
          </section>
        </div>

        {/* Sağ İşlemler */}
        <div className="space-y-6">
          {validNext.length > 0 && (
            <form
              onSubmit={handleStatus}
              className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3"
            >
              <h3 className="font-serif text-lg text-primary">Durum Değiştir</h3>
              <Field label="Yeni Durum">
                <SelectInput value={newStatus} onChange={(e) => setNewStatus(e.target.value)}>
                  {validNext.map((s) => (
                    <option key={s} value={s}>
                      {s}
                    </option>
                  ))}
                </SelectInput>
              </Field>
              <Field label="Not">
                <TextInput value={statusNote} onChange={(e) => setStatusNote(e.target.value)} />
              </Field>
              <button
                type="submit"
                disabled={busyStatus}
                className="w-full py-2 rounded-md bg-primary text-white text-sm font-medium hover:bg-primary-light disabled:opacity-50"
              >
                {busyStatus ? "Güncelleniyor..." : "Durumu Güncelle"}
              </button>
            </form>
          )}

          <form
            onSubmit={(e) => handleQuote(e, hasQuotes)}
            className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3"
          >
            <h3 className="font-serif text-lg text-primary">
              {hasQuotes ? "Teklifi Revize Et" : "Teklif Oluştur"}
            </h3>
            <Field label="Tutar (TRY)" required>
              <TextInput
                type="number"
                step="0.01"
                min="1"
                value={amount}
                onChange={(e) => setAmount(e.target.value)}
                required
              />
            </Field>
            <Field label="Üretim Süresi (Gün)" required>
              <TextInput
                type="number"
                min="1"
                value={days}
                onChange={(e) => setDays(e.target.value)}
                required
              />
            </Field>
            <Field label="Geçerlilik Tarihi" required>
              <TextInput
                type="date"
                value={validUntil}
                onChange={(e) => setValidUntil(e.target.value)}
                required
              />
            </Field>
            <Field label="Açıklama">
              <TextAreaInput
                rows={2}
                value={quoteNote}
                onChange={(e) => setQuoteNote(e.target.value)}
              />
            </Field>
            <button
              type="submit"
              disabled={busyQuote}
              className="w-full py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark disabled:opacity-50"
            >
              {busyQuote ? "Gönderiliyor..." : hasQuotes ? "Teklifi Revize Et" : "Teklif Gönder"}
            </button>
          </form>

          <form
            onSubmit={handleAddNote}
            className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3"
          >
            <h3 className="font-serif text-lg text-primary">İç Not</h3>
            <TextAreaInput
              rows={3}
              value={adminNote}
              onChange={(e) => setAdminNote(e.target.value)}
              required
            />
            <button
              type="submit"
              disabled={busyNote}
              className="w-full py-2 rounded-md border border-sage/50 text-sm font-medium text-primary hover:bg-surface disabled:opacity-50"
            >
              {busyNote ? "Kaydediliyor..." : "Not Ekle"}
            </button>
          </form>
        </div>
      </div>
    </div>
  );
}
