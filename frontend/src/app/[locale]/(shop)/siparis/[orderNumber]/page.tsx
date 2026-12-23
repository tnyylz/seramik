"use client";

import { use, useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { useLocale, useTranslations } from "next-intl";
import { ApiError } from "@/lib/auth-api";
import { OrderDetailDto, ordersApi, paymentsApi } from "@/lib/commerce-api";
import { formatPrice } from "@/lib/catalog-api";

export default function OrderResultPage({
  params,
}: {
  params: Promise<{ orderNumber: string }>;
}) {
  const { orderNumber } = use(params);
  const searchParams = useSearchParams();
  const paymentParam = searchParams.get("payment");
  const t = useTranslations("orderResult");
  const locale = useLocale();

  const [order, setOrder] = useState<OrderDetailDto | null>(null);
  const [guestEmail, setGuestEmail] = useState("");
  const [needsLookup, setNeedsLookup] = useState(false);
  const [errMsg, setErrMsg] = useState<string | null>(null);

  useEffect(() => {
    ordersApi.getByNumber(orderNumber).then((res) => {
      if (res) {
        setOrder(res);
      } else {
        setNeedsLookup(true);
      }
    });
  }, [orderNumber]);

  const handleLookup = async (e: React.FormEvent) => {
    e.preventDefault();
    const res = await ordersApi.getByNumber(orderNumber, guestEmail);
    if (res) {
      setOrder(res);
      setNeedsLookup(false);
    }
  };

  const handleRetryPayment = async () => {
    if (!order) return;
    setErrMsg(null);
    try {
      const res = await paymentsApi.initializeIyzico({
        orderNumber: order.orderNumber,
        guestEmail: order.contactEmail,
        locale,
      });
      window.location.href = res.paymentPageUrl;
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "Ödeme başlatılamadı.");
    }
  };

  const handleCancel = async () => {
    if (!order) return;
    try {
      await ordersApi.cancel(order.orderNumber, order.contactEmail);
      const updated = await ordersApi.getByNumber(order.orderNumber, order.contactEmail);
      if (updated) setOrder(updated);
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "İptal edilemedi.");
    }
  };

  return (
    <div className="min-h-screen bg-background text-text py-12 px-4">
      <div className="max-w-3xl mx-auto space-y-6">
        {paymentParam === "success" && (
          <div className="p-6 rounded-xl bg-surface border border-primary/30 space-y-2">
            <h1 className="font-serif text-3xl text-primary">{t("successTitle")}</h1>
            <p className="text-sm text-text-muted">{t("successDesc")}</p>
          </div>
        )}
        {paymentParam === "failed" && (
          <div className="p-6 rounded-xl bg-accent/10 border border-accent/30 space-y-2">
            <h1 className="font-serif text-3xl text-accent-dark">{t("failedTitle")}</h1>
            <p className="text-sm text-text-muted">{t("failedDesc")}</p>
          </div>
        )}

        {errMsg && (
          <div className="p-3 rounded-md bg-accent/10 text-sm text-accent-dark">{errMsg}</div>
        )}

        {needsLookup && !order && (
          <form onSubmit={handleLookup} className="bg-white/80 border border-sage/30 rounded-xl p-6 space-y-4">
            <h2 className="font-serif text-xl text-primary">{t("guestLookupTitle")}</h2>
            <input
              type="email"
              required
              value={guestEmail}
              onChange={(e) => setGuestEmail(e.target.value)}
              placeholder={t("guestEmailLabel")}
              className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background"
            />
            <button type="submit" className="px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm">
              {t("lookupButton")}
            </button>
          </form>
        )}

        {order && (
          <div className="bg-white/80 border border-sage/30 rounded-xl p-6 space-y-5">
            <div className="flex flex-wrap justify-between gap-4 border-b border-sage/25 pb-4">
              <div>
                <p className="text-xs text-text-muted">{t("orderNumber")}</p>
                <p className="font-mono font-semibold text-primary">{order.orderNumber}</p>
              </div>
              <div>
                <p className="text-xs text-text-muted">{t("status")}</p>
                <p className="font-medium">{order.status}</p>
              </div>
              <div>
                <p className="text-xs text-text-muted">Total</p>
                <p className="font-semibold text-primary">{formatPrice(order.totalAmount, locale)}</p>
              </div>
            </div>

            <div className="space-y-2 text-sm">
              {order.items.map((item) => (
                <div key={item.id} className="flex justify-between">
                  <span>{item.productName} × {item.quantity}</span>
                  <span>{formatPrice(item.totalPrice, locale)}</span>
                </div>
              ))}
            </div>

            {(order.status === "pendingPayment" || order.status === "paymentFailed") && (
              <div className="flex gap-3 pt-2">
                <button
                  type="button"
                  onClick={handleRetryPayment}
                  className="px-5 py-2.5 rounded-md bg-accent text-white text-sm font-medium cursor-pointer"
                >
                  {t("retryPayment")}
                </button>
                <button
                  type="button"
                  onClick={handleCancel}
                  className="px-5 py-2.5 rounded-md border border-sage/60 text-sm cursor-pointer"
                >
                  {t("cancelOrder")}
                </button>
              </div>
            )}
          </div>
        )}
      </div>
    </div>
  );
}
