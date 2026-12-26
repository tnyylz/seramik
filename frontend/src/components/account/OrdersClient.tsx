"use client";

import { useQuery } from "@tanstack/react-query";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { ordersApi } from "@/lib/commerce-api";
import { formatPrice } from "@/lib/catalog-api";

const STATUS_LABELS: Record<string, string> = {
  pendingPayment: "Ödeme Bekleniyor",
  paymentFailed: "Ödeme Başarısız",
  processing: "Hazırlanıyor",
  inProduction: "Üretimde",
  shipped: "Kargoya Verildi",
  delivered: "Teslim Edildi",
  cancelled: "İptal Edildi",
  refunded: "İptal / Ödeme İadesi",
  partiallyRefunded: "Kısmi İade",
};

export function OrdersClient() {
  const t = useTranslations("accountPage");
  const locale = useLocale();
  const { data: orders = [], isLoading } = useQuery({
    queryKey: ["orders", "mine"],
    queryFn: ordersApi.listMine,
  });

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
      {orders.map((o) => (
        <Link
          key={o.id}
          href={`/siparis/${o.orderNumber}`}
          className="bg-white/80 border border-sage/30 rounded-xl p-5 hover:border-primary/40 transition-colors flex flex-wrap justify-between items-center gap-4"
        >
          <div>
            <p className="font-mono font-semibold text-primary">{o.orderNumber}</p>
            <p className="text-xs text-text-muted">
              {new Date(o.createdAt).toLocaleDateString(locale)}
            </p>
          </div>
          <div className="flex items-center gap-3">
            <span className="px-2.5 py-1 rounded-full bg-surface border border-sage/40 text-xs font-medium text-primary">
              {STATUS_LABELS[o.status] ?? o.status}
            </span>
            <span className="font-semibold text-primary">
              {formatPrice(o.totalAmount, locale)}
            </span>
          </div>
        </Link>
      ))}
    </div>
  );
}
