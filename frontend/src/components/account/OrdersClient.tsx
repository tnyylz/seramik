"use client";

import { useEffect, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { ordersApi } from "@/lib/commerce-api";
import { ApiError } from "@/lib/auth-api";
import { formatPrice } from "@/lib/catalog-api";

const STATUS_LABELS: Record<string, string> = {
  pendingPayment: "Ödeme Bekleniyor",
  paymentFailed: "Ödeme Başarısız",
  processing: "Hazırlanıyor",
  inProduction: "Üretimde",
  shipped: "Kargoya Verildi",
  delivered: "Teslim Edildi",
  cancelled: "İptal Edildi",
  refunded: "İade Edildi",
  partiallyRefunded: "Kısmi İade",
};

const REFUNDABLE_STATUSES = new Set([
  "processing",
  "inProduction",
  "shipped",
  "delivered",
]);

export function OrdersClient() {
  const t = useTranslations("accountPage");
  const locale = useLocale();
  const { data: orders = [], isLoading } = useQuery({
    queryKey: ["orders", "mine"],
    queryFn: ordersApi.listMine,
  });

  const [activeOrderNo, setActiveOrderNo] = useState<string | null>(null);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [fading, setFading] = useState(false);

  useEffect(() => {
    if (!feedback && !errorMsg) {
      setFading(false);
      return;
    }
    setFading(false);
    const t1 = setTimeout(() => setFading(true), 1000);
    const t2 = setTimeout(() => {
      setFeedback(null);
      setErrorMsg(null);
      setFading(false);
    }, 1500);
    return () => {
      clearTimeout(t1);
      clearTimeout(t2);
    };
  }, [feedback, errorMsg]);

  const submitRefund = async (orderNumber: string) => {
    if (reason.trim().length < 5) {
      setErrorMsg("Lütfen en az 5 karakterlik bir iade nedeni yazın.");
      return;
    }
    setBusy(true);
    setErrorMsg(null);
    try {
      await ordersApi.requestRefund(orderNumber, reason.trim());
      setFeedback(`${orderNumber} için iade talebiniz alındı.`);
      setActiveOrderNo(null);
      setReason("");
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.message : "İade talebi gönderilemedi.");
    } finally {
      setBusy(false);
    }
  };

  if (isLoading) {
    return <p className="text-sm text-text-muted">...</p>;
  }

  if (orders.length === 0) {
    return (
      <div className="bg-white/70 border border-sage/30 rounded-xl p-10 text-center text-text-muted font-sans">
        {t("emptyOrders")}
      </div>
    );
  }

  return (
    <div className="space-y-3">
      {feedback && (
        <div
          className={`rounded-lg border border-sage/40 bg-sage/15 px-4 py-2.5 text-xs text-primary font-medium transition-opacity duration-500 ${
            fading ? "opacity-0" : "opacity-100"
          }`}
        >
          {feedback}
        </div>
      )}
      {errorMsg && (
        <div
          className={`rounded-lg border border-accent/40 bg-accent/10 px-4 py-2.5 text-xs text-accent-dark font-medium transition-opacity duration-500 ${
            fading ? "opacity-0" : "opacity-100"
          }`}
        >
          {errorMsg}
        </div>
      )}

      {orders.map((o) => {
        const canRefund = REFUNDABLE_STATUSES.has(o.status);
        const isOpen = activeOrderNo === o.orderNumber;
        return (
          <div
            key={o.id}
            className="bg-white/80 border border-sage/30 rounded-xl p-5 hover:border-primary/40 transition-colors space-y-3"
          >
            <div className="flex flex-wrap justify-between items-center gap-4">
              <Link href={`/siparis/${o.orderNumber}`} className="hover:underline">
                <p className="font-mono font-semibold text-primary">{o.orderNumber}</p>
                <p className="text-xs text-text-muted">
                  {new Date(o.createdAt).toLocaleDateString(locale)}
                </p>
              </Link>

              <div className="flex items-center gap-3">
                <span className="px-2.5 py-1 rounded-full bg-surface border border-sage/40 text-xs font-medium text-primary">
                  {STATUS_LABELS[o.status] ?? o.status}
                </span>
                <span className="font-semibold text-primary">
                  {formatPrice(o.totalAmount, locale)}
                </span>
                {canRefund && (
                  <button
                    type="button"
                    onClick={() => {
                      setActiveOrderNo(isOpen ? null : o.orderNumber);
                      setReason("");
                    }}
                    className="px-3 py-1.5 rounded-lg border border-accent/40 text-xs font-medium text-accent-dark hover:bg-accent/10 cursor-pointer"
                  >
                    {locale === "en" ? "Request Refund" : "İade Talebi"}
                  </button>
                )}
              </div>
            </div>

            {isOpen && (
              <div className="pt-3 border-t border-sage/20 flex flex-col sm:flex-row gap-2">
                <input
                  type="text"
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  placeholder={
                    locale === "en"
                      ? "Reason for refund (min 5 chars)..."
                      : "İade nedeninizi yazın (en az 5 karakter)..."
                  }
                  className="flex-1 rounded-lg border border-sage/50 px-3 py-1.5 text-xs"
                />
                <button
                  type="button"
                  disabled={busy}
                  onClick={() => submitRefund(o.orderNumber)}
                  className="px-4 py-1.5 rounded-lg bg-primary text-white text-xs font-medium hover:bg-primary/90 disabled:opacity-50 cursor-pointer"
                >
                  {busy ? "..." : locale === "en" ? "Submit" : "Talebi Gönder"}
                </button>
              </div>
            )}
          </div>
        );
      })}
    </div>
  );
}
