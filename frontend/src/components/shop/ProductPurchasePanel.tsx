"use client";

import { useEffect, useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Link, useRouter } from "@/i18n/routing";
import { ApiError } from "@/lib/auth-api";
import { cartApi } from "@/lib/commerce-api";
import {
  formatPrice,
  ProductDetailDto,
  ProductVariantDto,
} from "@/lib/catalog-api";

export function ProductPurchasePanel({
  product,
  locale,
  labels,
}: {
  product: ProductDetailDto;
  locale: string;
  labels: {
    selectVariant: string;
    addToCart: string;
    buyNow: string;
    comingSoonNote: string;
    badgeUnique: string;
    badgeInStock: string;
    badgePreOrder: string;
    badgeOutOfStock: string;
  };
}) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [selectedVariant, setSelectedVariant] = useState<ProductVariantDto | null>(
    product.variants[0] ?? null
  );
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [fading, setFading] = useState(false);

  const { data: cart } = useQuery({
    queryKey: ["cart", locale],
    queryFn: () => cartApi.get(locale),
  });

  const cartItem = cart?.items.find(
    (item) =>
      item.productId === product.id &&
      (item.productVariantId ?? null) === (selectedVariant?.id ?? null)
  );

  useEffect(() => {
    if (!feedback && !errorMsg) {
      setFading(false);
      return;
    }
    setFading(false);
    const fadeTimer = setTimeout(() => setFading(true), 1000);
    const clearTimer = setTimeout(() => {
      setFeedback(null);
      setErrorMsg(null);
      setFading(false);
    }, 1500);
    return () => {
      clearTimeout(fadeTimer);
      clearTimeout(clearTimer);
    };
  }, [feedback, errorMsg]);
  const [notifyEmail, setNotifyEmail] = useState("");
  const [notifySent, setNotifySent] = useState(false);
  const [favSaved, setFavSaved] = useState(false);

  const activePrice = selectedVariant ? selectedVariant.price : product.basePrice;
  const activeStock = selectedVariant ? selectedVariant.availableStock : product.availableStock;
  const canPurchase = activeStock > 0 || product.preOrderEnabled;

  const badgeText =
    product.productType === "unique"
      ? labels.badgeUnique
      : activeStock > 0
      ? labels.badgeInStock
      : product.preOrderEnabled
      ? labels.badgePreOrder.replace("{days}", String(product.estimatedProductionDays ?? 14))
      : labels.badgeOutOfStock;

  const handleAdd = async (redirectToCheckout: boolean) => {
    setBusy(true);
    setFeedback(null);
    setErrorMsg(null);
    try {
      const updated = await cartApi.addItem(
        {
          productId: product.id,
          productVariantId: selectedVariant?.id ?? null,
          quantity: 1,
        },
        locale
      );
      queryClient.setQueryData(["cart", locale], updated);
      await queryClient.invalidateQueries({ queryKey: ["cart"] });
      if (redirectToCheckout) {
        router.push("/odeme");
      } else {
        setFeedback(locale === "en" ? "Added to cart." : "Sepete eklendi.");
      }
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.message : "Sepete eklenemedi.");
    } finally {
      setBusy(false);
    }
  };

  const handleUpdateQty = async (nextQty: number) => {
    if (!cartItem) return;
    setBusy(true);
    setFeedback(null);
    setErrorMsg(null);
    try {
      const updated =
        nextQty <= 0
          ? await cartApi.removeItem(cartItem.id, locale)
          : await cartApi.updateQty(cartItem.id, nextQty, locale);
      queryClient.setQueryData(["cart", locale], updated);
      await queryClient.invalidateQueries({ queryKey: ["cart"] });
      setFeedback(
        nextQty <= 0
          ? locale === "en"
            ? "Removed from cart."
            : "Sepetten çıkarıldı."
          : locale === "en"
            ? "Cart updated."
            : "Sepet güncellendi."
      );
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.message : "Sepet güncellenemedi.");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-3">
        <span className="inline-block px-3 py-1 rounded-full text-xs font-sans font-medium bg-surface text-primary border border-sage/40">
          {badgeText}
        </span>
      </div>

      <p className="font-sans text-3xl font-semibold text-primary">
        {formatPrice(activePrice, locale)}
      </p>

      {product.variants.length > 0 && (
        <div className="space-y-2.5">
          <p className="text-sm font-sans font-medium text-text">
            {labels.selectVariant}
          </p>
          <div className="flex flex-wrap gap-2.5">
            {product.variants.map((variant) => {
              const isSelected = selectedVariant?.id === variant.id;
              return (
                <button
                  key={variant.id}
                  type="button"
                  onClick={() => setSelectedVariant(variant)}
                  className={`px-3.5 py-2 rounded-md text-sm font-sans border transition-colors cursor-pointer ${
                    isSelected
                      ? "border-primary bg-primary text-text-on-primary"
                      : "border-sage/50 bg-white/70 text-text hover:border-primary"
                  }`}
                >
                  {variant.optionValue}
                </button>
              );
            })}
          </div>
        </div>
      )}

      {feedback && (
        <p
          className={`text-sm text-primary bg-surface px-3 py-2 rounded-md font-sans transition-opacity duration-500 ${
            fading ? "opacity-0" : "opacity-100"
          }`}
        >
          {feedback}
        </p>
      )}
      {errorMsg && (
        <p
          className={`text-sm text-accent-dark bg-accent/10 px-3 py-2 rounded-md font-sans transition-opacity duration-500 ${
            fading ? "opacity-0" : "opacity-100"
          }`}
        >
          {errorMsg}
        </p>
      )}

      {/* Terrakota (#C8754A / bg-accent) yalnızca satın alma butonlarında kullanılır */}
      <div className="space-y-3 pt-2">
        {cartItem && (
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-md border border-primary/30 bg-surface/70 px-3.5 py-2.5 text-sm font-sans">
            <div className="flex items-center gap-2 text-primary font-medium">
              <span>✓</span>
              <span>
                {locale === "en"
                  ? `In cart (${cartItem.quantity})`
                  : `Sepetinizde (${cartItem.quantity} adet)`}
              </span>
              <Link
                href="/sepet"
                className="text-xs underline underline-offset-2 text-secondary hover:text-primary ml-1"
              >
                {locale === "en" ? "View Cart" : "Sepete Git"}
              </Link>
            </div>
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                disabled={busy}
                onClick={() => handleUpdateQty(cartItem.quantity - 1)}
                aria-label={locale === "en" ? "Decrease quantity" : "Adedi azalt"}
                className="w-8 h-8 rounded border border-sage/60 bg-white text-primary font-medium hover:bg-surface disabled:opacity-50 cursor-pointer"
              >
                −
              </button>
              <span className="w-8 text-center font-medium text-text">
                {cartItem.quantity}
              </span>
              <button
                type="button"
                disabled={
                  busy ||
                  product.productType === "unique" ||
                  (!product.preOrderEnabled && cartItem.quantity >= activeStock)
                }
                onClick={() => handleUpdateQty(cartItem.quantity + 1)}
                aria-label={locale === "en" ? "Increase quantity" : "Adedi artır"}
                className="w-8 h-8 rounded border border-sage/60 bg-white text-primary font-medium hover:bg-surface disabled:opacity-50 cursor-pointer"
              >
                +
              </button>
              <button
                type="button"
                disabled={busy}
                onClick={() => handleUpdateQty(0)}
                aria-label={locale === "en" ? "Remove from cart" : "Sepetten çıkar"}
                title={locale === "en" ? "Remove from cart" : "Sepetten çıkar"}
                className="ml-1 p-1.5 rounded border border-accent/40 text-accent-dark hover:bg-accent/10 disabled:opacity-50 cursor-pointer"
              >
                <svg
                  xmlns="http://www.w3.org/2000/svg"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="1.75"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  className="w-4 h-4"
                >
                  <path d="M3 6h18" />
                  <path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />
                  <path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6" />
                </svg>
              </button>
            </div>
          </div>
        )}
        <div className="flex flex-col sm:flex-row gap-3">
          <button
            type="button"
            disabled={!canPurchase || busy || (cartItem ? product.productType === "unique" : false)}
            onClick={() => handleAdd(false)}
            className="flex-1 px-6 py-3.5 rounded-md bg-accent text-white font-sans font-medium hover:bg-accent-dark transition-colors disabled:opacity-50 disabled:cursor-not-allowed cursor-pointer"
          >
            {cartItem
              ? locale === "en"
                ? "Added to Cart (+1)"
                : "Sepete Eklendi (+1)"
              : labels.addToCart}
          </button>
          <button
            type="button"
            disabled={!canPurchase || busy}
            onClick={() => handleAdd(true)}
            className="flex-1 px-6 py-3.5 rounded-md border border-primary text-primary font-sans font-medium hover:bg-surface transition-colors disabled:opacity-50 disabled:cursor-not-allowed cursor-pointer"
          >
            {labels.buyNow}
          </button>
          <button
            type="button"
            onClick={async () => {
              try {
                const csrfRes = await fetch("/api/v1/auth/csrf", { credentials: "include", cache: "no-store" });
                const { token } = (await csrfRes.json()) as { token: string };
                const res = await fetch(`/api/v1/favorites/${product.id}`, {
                  method: favSaved ? "DELETE" : "POST",
                  credentials: "include",
                  headers: { "X-XSRF-TOKEN": token },
                });
                if (res.status === 401) {
                  setErrorMsg(locale === "en" ? "Please sign in to save favorites." : "Favorilere eklemek için giriş yapın.");
                  return;
                }
                if (res.ok) {
                  setFavSaved(!favSaved);
                  setFeedback(!favSaved ? (locale === "en" ? "Added to favorites." : "Favorilere eklendi.") : (locale === "en" ? "Removed from favorites." : "Favorilerden çıkarıldı."));
                }
              } catch {
                // ignore
              }
            }}
            className="px-4 py-3.5 rounded-md border border-sage/50 text-primary hover:bg-surface text-sm"
            title={locale === "en" ? "Favorite" : "Favori"}
          >
            {favSaved ? "♥" : "♡"}
          </button>
        </div>

        {!canPurchase && product.productType === "unique" && (
          <div className="rounded-lg border border-sage/40 bg-surface/60 p-4 space-y-3">
            <p className="text-xs font-medium text-primary">
              {locale === "en"
                ? "This one-of-a-kind piece has been sold."
                : "Bu tekil el yapımı parça satılmıştır."}
            </p>
            <Link
              href={`/ozel-siparis?ref=${encodeURIComponent(product.name)}`}
              className="inline-block px-4 py-2 rounded-md bg-primary text-text-on-primary text-xs font-medium hover:bg-primary/90 transition-colors"
            >
              {locale === "en"
                ? "Request Similar Custom Piece"
                : "Benzerini Özel Sipariş Ver"}
            </Link>
          </div>
        )}

        {!canPurchase && product.productType !== "unique" && (
          <form
            onSubmit={async (e) => {
              e.preventDefault();
              setErrorMsg(null);
              const csrfRes = await fetch("/api/v1/auth/csrf", { credentials: "include", cache: "no-store" });
              const { token } = (await csrfRes.json()) as { token: string };
              const res = await fetch(`/api/v1/products/${product.id}/back-in-stock`, {
                method: "POST",
                credentials: "include",
                headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": token },
                body: JSON.stringify({ productVariantId: selectedVariant?.id ?? null, email: notifyEmail }),
              });
              if (res.ok) {
                setNotifySent(true);
              } else {
                setErrorMsg(locale === "en" ? "Could not subscribe." : "Kayıt alınamadı, e-postayı kontrol edin.");
              }
            }}
            className="rounded-lg border border-sage/40 bg-white/80 p-3 space-y-2"
          >
            <div className="text-xs font-medium text-primary">
              {locale === "en" ? "Notify me when back in stock" : "Stoğa gelince haber ver"}
            </div>
            {notifySent ? (
              <p className="text-xs text-primary">
                {locale === "en" ? "You will be notified by email." : "Stok yenilendiğinde e-posta ile bilgilendirileceksiniz."}
              </p>
            ) : (
              <div className="flex gap-2">
                <input
                  type="email"
                  value={notifyEmail}
                  onChange={(e) => setNotifyEmail(e.target.value)}
                  placeholder="E-posta adresiniz"
                  className="flex-1 rounded border border-sage/50 px-2.5 py-1.5 text-xs"
                  required
                />
                <button type="submit" className="px-3 py-1.5 rounded bg-primary text-white text-xs font-medium">
                  {locale === "en" ? "Notify" : "Haber Ver"}
                </button>
              </div>
            )}
          </form>
        )}
      </div>
    </div>
  );
}
