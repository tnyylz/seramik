"use client";

import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useLocale, useTranslations } from "next-intl";
import { ApiError, fetchMe } from "@/lib/auth-api";
import { addressesApi, cartApi, ordersApi, paymentsApi } from "@/lib/commerce-api";
import { formatPrice } from "@/lib/catalog-api";

export default function CheckoutPage() {
  const t = useTranslations("checkoutPage");
  const tCart = useTranslations("cartPage");
  const locale = useLocale();
  const queryClient = useQueryClient();

  const [selectedAddressId, setSelectedAddressId] = useState<string>("");
  const [discountCode, setDiscountCode] = useState("");
  const [giftCardCode, setGiftCardCode] = useState("");
  const [serverError, setServerError] = useState<string | null>(null);
  const [redirecting, setRedirecting] = useState(false);

  const { data: me } = useQuery({ queryKey: ["auth", "me"], queryFn: fetchMe });
  const { data: cart } = useQuery({
    queryKey: ["cart", locale],
    queryFn: () => cartApi.get(locale),
  });
  const { data: addresses = [] } = useQuery({
    queryKey: ["addresses"],
    queryFn: addressesApi.list,
    enabled: Boolean(me?.authenticated),
  });

  const schema = z.object({
    contactEmail: z.string().email(),
    contactPhone: z.string().min(5),
    firstName: z.string().optional(),
    lastName: z.string().optional(),
    phone: z.string().optional(),
    addressLine1: z.string().optional(),
    addressLine2: z.string().optional(),
    city: z.string().optional(),
    district: z.string().optional(),
    postalCode: z.string().optional(),
    isGiftWrapped: z.boolean().optional(),
    giftNote: z.string().max(500).optional(),
    acceptedDistanceSales: z.literal(true),
    acceptedPreInformation: z.literal(true),
  });

  type FormValues = z.infer<typeof schema>;

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      contactEmail: me?.user?.email ?? "",
      isGiftWrapped: false,
    },
  });

  const onSubmit = async (values: FormValues) => {
    setServerError(null);
    setRedirecting(true);
    try {
      const order = await ordersApi.checkout({
        contactEmail: values.contactEmail,
        contactPhone: values.contactPhone,
        shippingAddressId: selectedAddressId || null,
        shippingAddress: selectedAddressId
          ? null
          : {
              firstName: values.firstName || "Müşteri",
              lastName: values.lastName || "-",
              phone: values.phone || values.contactPhone,
              addressLine1: values.addressLine1 || "",
              addressLine2: values.addressLine2 || null,
              city: values.city || "İstanbul",
              district: values.district || "Kadıköy",
              postalCode: values.postalCode || null,
            },
        billingSameAsShipping: true,
        billingAddress: null,
        isGiftWrapped: Boolean(values.isGiftWrapped),
        giftNote: values.giftNote || null,
        acceptedDistanceSales: values.acceptedDistanceSales,
        acceptedPreInformation: values.acceptedPreInformation,
        locale,
        discountCode: discountCode.trim() || null,
        giftCardCode: giftCardCode.trim() || null,
      });

      if (order.totalAmount <= 0) {
        await queryClient.invalidateQueries({ queryKey: ["cart"] });
        window.location.href = `/${locale}/siparis/${order.orderNumber}?payment=success`;
        return;
      }

      const init = await paymentsApi.initializeIyzico({
        orderNumber: order.orderNumber,
        guestEmail: values.contactEmail,
        locale,
      });

      await queryClient.invalidateQueries({ queryKey: ["cart"] });
      window.location.href = init.paymentPageUrl;
    } catch (err) {
      setRedirecting(false);
      setServerError(err instanceof ApiError ? err.message : "Ödeme başlatılamadı.");
    }
  };

  return (
    <div className="min-h-screen bg-background text-text">
      <div className="max-w-5xl mx-auto px-4 sm:px-6 lg:px-8 py-10 space-y-6">
        <h1 className="font-serif text-3xl text-primary border-b border-sage/30 pb-4">
          {t("title")}
        </h1>

        {serverError && (
          <div className="p-3 rounded-md bg-accent/10 border border-accent/30 text-sm text-accent-dark">
            {serverError}
          </div>
        )}

        <form onSubmit={handleSubmit(onSubmit)} className="grid grid-cols-1 lg:grid-cols-12 gap-8 items-start">
          <div className="lg:col-span-7 space-y-6 bg-white/80 border border-sage/30 rounded-xl p-6">
            <section className="space-y-3">
              <h2 className="font-serif text-xl text-primary">{t("contactTitle")}</h2>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs text-text-muted mb-1">{t("email")}</label>
                  <input
                    type="email"
                    {...register("contactEmail")}
                    className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background"
                  />
                  {errors.contactEmail && <p className="text-xs text-accent-dark mt-1">!</p>}
                </div>
                <div>
                  <label className="block text-xs text-text-muted mb-1">{t("phone")}</label>
                  <input
                    type="tel"
                    {...register("contactPhone")}
                    className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background"
                  />
                  {errors.contactPhone && <p className="text-xs text-accent-dark mt-1">!</p>}
                </div>
              </div>
            </section>

            <section className="space-y-3 pt-2 border-t border-sage/20">
              <h2 className="font-serif text-xl text-primary">{t("shippingTitle")}</h2>
              {addresses.length > 0 && (
                <div className="space-y-2">
                  <label className="block text-xs text-text-muted">{t("savedAddresses")}</label>
                  <select
                    value={selectedAddressId}
                    onChange={(e) => setSelectedAddressId(e.target.value)}
                    className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background text-sm"
                  >
                    <option value="">{t("newAddress")}</option>
                    {addresses.map((a) => (
                      <option key={a.id} value={a.id}>
                        {a.firstName} {a.lastName} — {a.addressLine1}, {a.district}/{a.city}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              {!selectedAddressId && (
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <input placeholder={t("firstName")} {...register("firstName")} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
                  <input placeholder={t("lastName")} {...register("lastName")} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
                  <input placeholder={t("addressLine1")} {...register("addressLine1")} className="sm:col-span-2 px-3 py-2 rounded-md border border-sage/50 bg-background" />
                  <input placeholder={t("city")} {...register("city")} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
                  <input placeholder={t("district")} {...register("district")} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
                </div>
              )}
            </section>

            <section className="space-y-3 pt-2 border-t border-sage/20">
              <label className="flex items-center gap-2 text-sm cursor-pointer">
                <input type="checkbox" {...register("isGiftWrapped")} className="accent-primary" />
                <span>{t("giftWrap")}</span>
              </label>
              <textarea
                rows={2}
                placeholder={t("giftNote")}
                {...register("giftNote")}
                className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background text-sm"
              />
            </section>

            <section className="space-y-2.5 pt-2 border-t border-sage/20 text-sm">
              <label className="flex items-start gap-2 cursor-pointer">
                <input type="checkbox" {...register("acceptedDistanceSales")} className="mt-1 accent-primary" />
                <span>{t("acceptDistanceSales")}</span>
              </label>
              <label className="flex items-start gap-2 cursor-pointer">
                <input type="checkbox" {...register("acceptedPreInformation")} className="mt-1 accent-primary" />
                <span>{t("acceptPreInfo")}</span>
              </label>
            </section>
          </div>

          <aside className="lg:col-span-5 bg-white/80 border border-sage/30 rounded-xl p-6 space-y-4">
            {cart && (
              <>
                <div className="space-y-2 text-sm">
                  {cart.items.map((item) => (
                    <div key={item.id} className="flex justify-between">
                      <span>{item.productName} × {item.quantity}</span>
                      <span>{formatPrice(item.currentUnitPrice * item.quantity, locale)}</span>
                    </div>
                  ))}
                </div>
                <div className="border-t border-sage/25 pt-3 flex justify-between text-sm">
                  <span className="text-text-muted">{tCart("shipping")}</span>
                  <span>
                    {cart.shippingCost === 0
                      ? tCart("freeShipping")
                      : formatPrice(cart.shippingCost, locale)}
                  </span>
                </div>
                <div className="border-t border-sage/25 pt-3 space-y-2">
                  <input
                    type="text"
                    value={discountCode}
                    onChange={(e) => setDiscountCode(e.target.value)}
                    placeholder="İndirim kodu (varsa)"
                    className="w-full rounded-md border border-sage/50 px-3 py-1.5 text-xs uppercase"
                  />
                  <input
                    type="text"
                    value={giftCardCode}
                    onChange={(e) => setGiftCardCode(e.target.value)}
                    placeholder="Hediye çeki kodu (SRM-...)"
                    className="w-full rounded-md border border-sage/50 px-3 py-1.5 text-xs font-mono uppercase"
                  />
                </div>
                <div className="border-t border-sage/25 pt-3 flex justify-between font-semibold text-lg text-primary">
                  <span>{tCart("total")}</span>
                  <span>{formatPrice(cart.total, locale)}</span>
                </div>
              </>
            )}

            <button
              type="submit"
              disabled={isSubmitting || redirecting || !cart || cart.items.length === 0}
              className="w-full py-3.5 rounded-md bg-accent text-white font-sans font-medium hover:bg-accent-dark transition-colors disabled:opacity-60 cursor-pointer"
            >
              {redirecting ? t("processing") : t("payButton")}
            </button>
          </aside>
        </form>
      </div>
    </div>
  );
}
