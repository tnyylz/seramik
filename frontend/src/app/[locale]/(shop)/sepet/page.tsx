"use client";

import { useEffect, useState } from "react";
import Image from "next/image";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { ApiError } from "@/lib/auth-api";
import { cartApi } from "@/lib/commerce-api";
import { BLUR_PLACEHOLDER_DATA_URL, formatPrice } from "@/lib/catalog-api";

function ReservationCountdown({ expiresAt }: { expiresAt: string }) {
  const [remainingSec, setRemainingSec] = useState<number>(0);

  useEffect(() => {
    const update = () => {
      const diff = Math.max(0, Math.floor((new Date(expiresAt).getTime() - Date.now()) / 1000));
      setRemainingSec(diff);
    };
    update();
    const id = setInterval(update, 1000);
    return () => clearInterval(id);
  }, [expiresAt]);

  const mins = Math.floor(remainingSec / 60);
  const secs = remainingSec % 60;
  return (
    <span className="font-mono font-semibold text-primary">
      {String(mins).padStart(2, "0")}:{String(secs).padStart(2, "0")}
    </span>
  );
}

export default function CartPage() {
  const t = useTranslations("cartPage");
  const locale = useLocale();
  const queryClient = useQueryClient();
  const [errMsg, setErrMsg] = useState<string | null>(null);

  const { data: cart, isLoading } = useQuery({
    queryKey: ["cart", locale],
    queryFn: () => cartApi.get(locale),
  });

  const handleQty = async (id: string, nextQty: number) => {
    if (nextQty < 1) return;
    setErrMsg(null);
    try {
      await cartApi.updateQty(id, nextQty, locale);
      await queryClient.invalidateQueries({ queryKey: ["cart"] });
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "Güncellenemedi.");
    }
  };

  const handleRemove = async (id: string) => {
    setErrMsg(null);
    try {
      await cartApi.removeItem(id, locale);
      await queryClient.invalidateQueries({ queryKey: ["cart"] });
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "Silinemedi.");
    }
  };

  return (
    <div className="min-h-screen bg-background text-text">
      <div className="max-w-6xl mx-auto px-4 sm:px-6 lg:px-8 py-10 space-y-6">
        <div className="flex items-center justify-between border-b border-sage/30 pb-4">
          <h1 className="font-serif text-3xl text-primary">{t("title")}</h1>
          <Link href="/urunler" className="text-sm text-secondary hover:text-primary underline">
            {t("browse")}
          </Link>
        </div>

        {cart?.earliestReservationExpiresAt && (
          <div className="p-3.5 rounded-md bg-surface border border-sage/40 text-sm flex items-center justify-between">
            <span>{t("reservationTimer")}</span>
            <ReservationCountdown expiresAt={cart.earliestReservationExpiresAt} />
          </div>
        )}

        {errMsg && (
          <div className="p-3 rounded-md bg-accent/10 border border-accent/30 text-sm text-accent-dark">
            {errMsg}
          </div>
        )}

        {isLoading ? (
          <p className="text-sm text-text-muted py-12">...</p>
        ) : !cart || cart.items.length === 0 ? (
          <div className="bg-white/70 border border-sage/30 rounded-xl p-12 text-center space-y-4">
            <p className="text-text-muted">{t("empty")}</p>
            <Link
              href="/urunler"
              className="inline-block px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm font-medium"
            >
              {t("browse")}
            </Link>
          </div>
        ) : (
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-8 items-start">
            <div className="lg:col-span-8 space-y-4">
              {cart.items.map((item) => (
                <div
                  key={item.id}
                  className="bg-white/80 border border-sage/30 rounded-xl p-4 flex gap-4 items-center"
                >
                  <div className="relative w-20 h-24 rounded-md overflow-hidden bg-surface shrink-0">
                    {item.imageUrl ? (
                      <Image
                        src={item.imageUrl}
                        alt={item.productName}
                        fill
                        sizes="80px"
                        placeholder="blur"
                        blurDataURL={BLUR_PLACEHOLDER_DATA_URL}
                        className="object-cover"
                      />
                    ) : (
                      <div className="w-full h-full flex items-center justify-center text-xs text-sage-dark font-serif">
                        T&amp;S
                      </div>
                    )}
                  </div>

                  <div className="flex-1 min-w-0 space-y-1">
                    <Link
                      href={`/urunler/${item.productSlug}`}
                      className="font-serif text-lg text-primary hover:underline block truncate"
                    >
                      {item.productName}
                    </Link>
                    {item.variantName && (
                      <p className="text-xs text-text-muted">{item.variantName}</p>
                    )}
                    {item.preOrderEnabled && (
                      <p className="text-xs text-secondary font-medium">
                        {t("preOrderInfo", { days: item.estimatedProductionDays ?? 14 })}
                      </p>
                    )}
                    {item.priceChanged && (
                      <p className="text-xs text-accent-dark">
                        {t("priceChanged", {
                          oldPrice: formatPrice(item.unitPriceSnapshot, locale),
                        })}
                      </p>
                    )}
                    <p className="text-sm font-semibold text-primary">
                      {formatPrice(item.currentUnitPrice, locale)}
                    </p>
                  </div>

                  <div className="flex items-center gap-2">
                    {item.productType !== "unique" && (
                      <div className="flex items-center border border-sage/50 rounded-md overflow-hidden">
                        <button
                          type="button"
                          onClick={() => handleQty(item.id, item.quantity - 1)}
                          className="px-2.5 py-1 hover:bg-surface cursor-pointer"
                        >
                          -
                        </button>
                        <span className="px-3 text-sm">{item.quantity}</span>
                        <button
                          type="button"
                          onClick={() => handleQty(item.id, item.quantity + 1)}
                          className="px-2.5 py-1 hover:bg-surface cursor-pointer"
                        >
                          +
                        </button>
                      </div>
                    )}
                    <button
                      type="button"
                      onClick={() => handleRemove(item.id)}
                      className="text-xs text-text-muted hover:text-accent-dark underline cursor-pointer"
                    >
                      {t("remove")}
                    </button>
                  </div>
                </div>
              ))}
            </div>

            <aside className="lg:col-span-4 bg-white/80 border border-sage/30 rounded-xl p-6 space-y-4">
              <div className="flex justify-between text-sm">
                <span className="text-text-muted">{t("subtotal")}</span>
                <span>{formatPrice(cart.subtotal, locale)}</span>
              </div>
              <div className="flex justify-between text-sm">
                <span className="text-text-muted">{t("shipping")}</span>
                <span>
                  {cart.shippingCost === 0
                    ? t("freeShipping")
                    : formatPrice(cart.shippingCost, locale)}
                </span>
              </div>
              {cart.subtotal < cart.freeShippingThreshold && (
                <p className="text-xs text-secondary">
                  {t("freeShippingRemaining", {
                    amount: formatPrice(cart.freeShippingThreshold - cart.subtotal, locale),
                  })}
                </p>
              )}
              <div className="border-t border-sage/30 pt-3 flex justify-between font-semibold text-lg text-primary">
                <span>{t("total")}</span>
                <span>{formatPrice(cart.total, locale)}</span>
              </div>

              <Link
                href="/odeme"
                className="block w-full text-center py-3 rounded-md bg-accent text-white font-sans font-medium hover:bg-accent-dark transition-colors"
              >
                {t("proceedCheckout")}
              </Link>
            </aside>
          </div>
        )}
      </div>
    </div>
  );
}
