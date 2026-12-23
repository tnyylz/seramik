"use client";

import React, { useCallback, useEffect, useState } from "react";
import { Link } from "@/i18n/routing";
import { adminApi, type AdminOrderDetailDto } from "@/lib/admin-api";
import { CheckboxField, Field, SelectInput, TextAreaInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

const TRANSITIONS: Record<string, { value: string; label: string }[]> = {
  Processing: [
    { value: "InProduction", label: "Üretimde (InProduction)" },
    { value: "Shipped", label: "Kargoya Verildi (Shipped)" },
    { value: "Cancelled", label: "İptal Et (Cancelled)" },
  ],
  InProduction: [
    { value: "Shipped", label: "Kargoya Verildi (Shipped)" },
    { value: "Cancelled", label: "İptal Et (Cancelled)" },
  ],
  Shipped: [{ value: "Delivered", label: "Teslim Edildi (Delivered)" }],
};

function formatTry(val: number) {
  return new Intl.NumberFormat("tr-TR", {
    style: "currency",
    currency: "TRY",
    maximumFractionDigits: 2,
  }).format(val);
}

export function OrderDetailClient({ orderId }: { orderId: string }) {
  const { notify } = useToast();
  const [order, setOrder] = useState<AdminOrderDetailDto | null>(null);
  const [loading, setLoading] = useState(true);

  const [nextStatus, setNextStatus] = useState("");
  const [statusNote, setStatusNote] = useState("");
  const [busyStatus, setBusyStatus] = useState(false);

  const [carrierName, setCarrierName] = useState("");
  const [trackingNumber, setTrackingNumber] = useState("");
  const [trackingUrl, setTrackingUrl] = useState("");
  const [markShipped, setMarkShipped] = useState(true);
  const [busyShipment, setBusyShipment] = useState(false);

  const [internalNote, setInternalNote] = useState("");
  const [busyNote, setBusyNote] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getOrder(orderId);
      setOrder(res);
      const opts = TRANSITIONS[String(res.status)] ?? [];
      setNextStatus(opts[0]?.value ?? "");
      const latestShip = res.shipments[0];
      if (latestShip) {
        setCarrierName(latestShip.carrierName);
        setTrackingNumber(latestShip.trackingNumber);
        setTrackingUrl(latestShip.trackingUrl ?? "");
      }
    } catch (err) {
      notify(err instanceof Error ? err.message : "Sipariş detayı alınamadı.", "error");
    } finally {
      setLoading(false);
    }
  }, [orderId, notify]);

  useEffect(() => {
    load();
  }, [load]);

  const handleStatusChange = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!nextStatus) return;
    setBusyStatus(true);
    try {
      const updated = await adminApi.changeOrderStatus(orderId, {
        newStatus: nextStatus,
        note: statusNote.trim() || undefined,
      });
      setOrder(updated);
      setStatusNote("");
      setNextStatus((TRANSITIONS[String(updated.status)] ?? [])[0]?.value ?? "");
      notify("Sipariş durumu güncellendi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Durum değiştirilemedi.", "error");
    } finally {
      setBusyStatus(false);
    }
  };

  const handleShipment = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusyShipment(true);
    try {
      const updated = await adminApi.upsertShipment(orderId, {
        carrierName,
        trackingNumber,
        trackingUrl: trackingUrl.trim() || undefined,
        markShipped,
      });
      setOrder(updated);
      notify("Kargo bilgisi kaydedildi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Kargo kaydedilemedi.", "error");
    } finally {
      setBusyShipment(false);
    }
  };

  const handleAddNote = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!internalNote.trim()) return;
    setBusyNote(true);
    try {
      const updated = await adminApi.addOrderNote(orderId, internalNote.trim());
      setOrder(updated);
      setInternalNote("");
      notify("İç not eklendi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Not eklenemedi.", "error");
    } finally {
      setBusyNote(false);
    }
  };

  if (loading) return <div className="text-sm text-text-muted py-12">Yükleniyor...</div>;
  if (!order) return <div className="text-sm text-accent-dark py-12">Sipariş bulunamadı.</div>;

  const validTransitions = TRANSITIONS[String(order.status)] ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <Link href="/admin/siparisler" className="text-xs text-secondary hover:underline">
            ← Siparişlere Dön
          </Link>
          <h1 className="font-serif text-3xl text-primary mt-1">Sipariş #{order.orderNumber}</h1>
          <p className="text-xs text-text-muted mt-1">
            Durum: <strong>{String(order.status)}</strong> · Toplam: <strong>{formatTry(order.totalAmount)}</strong>
          </p>
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="lg:col-span-2 space-y-6">
          {/* Kalemler */}
          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
            <h2 className="font-serif text-xl text-primary">Sipariş Kalemleri</h2>
            <div className="divide-y divide-sage/20 text-sm">
              {order.items.map((item) => (
                <div key={item.id} className="py-2.5 flex items-center justify-between gap-3">
                  <div>
                    <div className="font-medium text-text">{item.productName}</div>
                    {item.variantName && <div className="text-xs text-text-muted">{item.variantName}</div>}
                    <div className="text-xs text-text-muted">
                      {item.quantity} adet × {formatTry(item.unitPrice)}
                    </div>
                  </div>
                  <div className="font-medium">{formatTry(item.totalPrice)}</div>
                </div>
              ))}
            </div>
            <div className="border-t border-sage/20 pt-3 text-xs text-text-muted space-y-1 text-right">
              <div>Ara Toplam: {formatTry(order.subtotal)}</div>
              <div>Kargo: {formatTry(order.shippingCost)}</div>
              {order.discountAmount > 0 && <div>İndirim: -{formatTry(order.discountAmount)}</div>}
              {order.giftCardAmount > 0 && <div>Hediye Çeki: -{formatTry(order.giftCardAmount)}</div>}
              <div className="text-sm font-semibold text-primary">Toplam: {formatTry(order.totalAmount)}</div>
            </div>
          </section>

          {/* Adres & Ödeme */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-2 text-sm">
              <h3 className="font-serif text-lg text-primary">Teslimat Adresi</h3>
              <div className="font-medium">
                {order.shippingAddress.firstName} {order.shippingAddress.lastName}
              </div>
              <div className="text-xs text-text-muted">{order.shippingAddress.phone}</div>
              <div className="text-xs text-text-muted">
                {order.shippingAddress.addressLine1} {order.shippingAddress.addressLine2}
              </div>
              <div className="text-xs text-text-muted">
                {order.shippingAddress.district} / {order.shippingAddress.city}
              </div>
            </section>
            <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-2 text-sm">
              <h3 className="font-serif text-lg text-primary">Ödeme Bilgileri</h3>
              {order.payments.length === 0 ? (
                <div className="text-xs text-text-muted">Ödeme kaydı yok.</div>
              ) : (
                order.payments.map((p) => (
                  <div key={p.id} className="text-xs space-y-1 border-b border-sage/15 pb-2 last:border-0">
                    <div>
                      Durum: <strong>{String(p.status)}</strong> · {formatTry(p.amount)}
                    </div>
                    <div className="text-text-muted">iyzico ID: {p.iyzicoPaymentId ?? "-"}</div>
                  </div>
                ))
              )}
            </section>
          </div>

          {/* Durum Geçmişi */}
          <section className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3">
            <h2 className="font-serif text-xl text-primary">Durum Geçmişi &amp; Notlar</h2>
            <ul className="divide-y divide-sage/20 text-xs">
              {order.statusHistory.map((h) => (
                <li key={h.id} className="py-2 flex items-start justify-between gap-3">
                  <div>
                    <span className="font-medium text-primary">
                      {String(h.fromStatus)} → {String(h.toStatus)}
                    </span>
                    {h.note && <div className="text-text-muted mt-0.5">{h.note}</div>}
                  </div>
                  <span className="text-text-muted shrink-0">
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
          {validTransitions.length > 0 && (
            <form
              onSubmit={handleStatusChange}
              className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3"
            >
              <h3 className="font-serif text-lg text-primary">Durum Değiştir</h3>
              <Field label="Yeni Durum">
                <SelectInput value={nextStatus} onChange={(e) => setNextStatus(e.target.value)}>
                  {validTransitions.map((opt) => (
                    <option key={opt.value} value={opt.value}>
                      {opt.label}
                    </option>
                  ))}
                </SelectInput>
              </Field>
              <Field label="Not (Opsiyonel)">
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
            onSubmit={handleShipment}
            className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3"
          >
            <h3 className="font-serif text-lg text-primary">Kargo Bilgisi</h3>
            <Field label="Kargo Firması" required>
              <TextInput
                value={carrierName}
                onChange={(e) => setCarrierName(e.target.value)}
                placeholder="Örn: Yurtiçi Kargo"
                required
              />
            </Field>
            <Field label="Takip Numarası" required>
              <TextInput
                value={trackingNumber}
                onChange={(e) => setTrackingNumber(e.target.value)}
                required
              />
            </Field>
            <Field label="Takip Linki (Opsiyonel)">
              <TextInput value={trackingUrl} onChange={(e) => setTrackingUrl(e.target.value)} />
            </Field>
            <CheckboxField
              label="Kargoya verildi olarak işaretle ve e-posta gönder"
              checked={markShipped}
              onChange={setMarkShipped}
            />
            <button
              type="submit"
              disabled={busyShipment}
              className="w-full py-2 rounded-md bg-secondary text-white text-sm font-medium hover:bg-secondary-dark disabled:opacity-50"
            >
              {busyShipment ? "Kaydediliyor..." : "Kargoyu Kaydet"}
            </button>
          </form>

          <form
            onSubmit={handleAddNote}
            className="rounded-xl border border-sage/30 bg-white/85 p-5 shadow-sm space-y-3"
          >
            <h3 className="font-serif text-lg text-primary">İç Not Ekle</h3>
            <TextAreaInput
              rows={3}
              value={internalNote}
              onChange={(e) => setInternalNote(e.target.value)}
              placeholder="Sadece yönetim ekibinin göreceği not..."
              required
            />
            <button
              type="submit"
              disabled={busyNote}
              className="w-full py-2 rounded-md border border-sage/50 text-sm font-medium text-primary hover:bg-surface disabled:opacity-50"
            >
              {busyNote ? "Ekleniyor..." : "Not Ekle"}
            </button>
          </form>
        </div>
      </div>
    </div>
  );
}
