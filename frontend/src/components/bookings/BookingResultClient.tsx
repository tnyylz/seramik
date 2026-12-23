"use client";

import { useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { useLocale, useTranslations } from "next-intl";
import { ApiError } from "@/lib/auth-api";
import { BookingDto, bookingsApi } from "@/lib/bookings-api";
import { paymentsApi } from "@/lib/commerce-api";
import { formatPrice } from "@/lib/catalog-api";

export function BookingResultClient({ referenceCode }: { referenceCode: string }) {
  const t = useTranslations("bookingResult");
  const locale = useLocale();
  const searchParams = useSearchParams();
  const paymentParam = searchParams.get("payment");

  const [booking, setBooking] = useState<BookingDto | null>(null);
  const [guestEmail, setGuestEmail] = useState("");
  const [needsLookup, setNeedsLookup] = useState(false);
  const [errMsg, setErrMsg] = useState<string | null>(null);

  useEffect(() => {
    bookingsApi.getByReference(referenceCode, locale).then((res) => {
      if (res) {
        setBooking(res);
      } else {
        setNeedsLookup(true);
      }
    });
  }, [referenceCode, locale]);

  const handleLookup = async (e: React.FormEvent) => {
    e.preventDefault();
    setErrMsg(null);
    const res = await bookingsApi.getByReference(referenceCode, locale, guestEmail);
    if (res) {
      setBooking(res);
      setNeedsLookup(false);
    } else {
      setErrMsg("Randevu bulunamadı veya e-posta eşleşmedi.");
    }
  };

  const handleRetryPayment = async () => {
    if (!booking) return;
    setErrMsg(null);
    try {
      const res = await paymentsApi.initializeIyzico({
        bookingReferenceCode: booking.referenceCode,
        guestEmail: booking.contactEmail,
        locale,
      });
      window.location.href = res.paymentPageUrl;
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "Ödeme başlatılamadı.");
    }
  };

  const handleCancel = async () => {
    if (!booking) return;
    setErrMsg(null);
    try {
      const updated = await bookingsApi.cancel(booking.referenceCode, {
        guestEmail: booking.contactEmail,
        locale,
      });
      setBooking(updated);
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "Randevu iptal edilemedi.");
    }
  };

  const icsHref = booking
    ? `/api/v1/bookings/${encodeURIComponent(booking.referenceCode)}/ics?locale=${encodeURIComponent(
        locale
      )}&guestEmail=${encodeURIComponent(booking.contactEmail)}`
    : "#";

  return (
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

      {!paymentParam && booking?.status === "pendingApproval" && (
        <div className="p-6 rounded-xl bg-surface border border-primary/30 space-y-2">
          <h1 className="font-serif text-3xl text-primary">{t("pendingApprovalTitle")}</h1>
          <p className="text-sm text-text-muted">{t("pendingApprovalDesc")}</p>
        </div>
      )}

      {!paymentParam && booking?.status === "confirmed" && (
        <div className="p-6 rounded-xl bg-surface border border-primary/30 space-y-2">
          <h1 className="font-serif text-3xl text-primary">{t("confirmedTitle")}</h1>
        </div>
      )}

      {errMsg && (
        <div className="p-3 rounded-md bg-accent/10 text-sm text-accent-dark">{errMsg}</div>
      )}

      {needsLookup && !booking && (
        <form
          onSubmit={handleLookup}
          className="bg-white/80 border border-sage/30 rounded-xl p-6 space-y-4"
        >
          <h2 className="font-serif text-xl text-primary">{t("guestLookupTitle")}</h2>
          <input
            type="email"
            required
            value={guestEmail}
            onChange={(e) => setGuestEmail(e.target.value)}
            placeholder={t("guestEmailLabel")}
            className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background"
          />
          <button
            type="submit"
            className="px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm cursor-pointer"
          >
            {t("lookupButton")}
          </button>
        </form>
      )}

      {booking && (
        <div className="bg-white/85 border border-sage/30 rounded-2xl p-6 space-y-5">
          <div className="flex flex-wrap justify-between gap-4 border-b border-sage/25 pb-4">
            <div>
              <p className="text-xs text-text-muted">{t("referenceCode")}</p>
              <p className="font-mono font-semibold text-primary">{booking.referenceCode}</p>
            </div>
            <div>
              <p className="text-xs text-text-muted">{t("status")}</p>
              <p className="font-medium">{booking.status}</p>
            </div>
            <div>
              <p className="text-xs text-text-muted">{t("partySize")}</p>
              <p className="font-medium">{booking.partySize}</p>
            </div>
          </div>

          <div className="space-y-2 text-sm">
            <h2 className="font-serif text-xl text-primary">{booking.serviceName}</h2>
            <p>
              <span className="text-text-muted">{t("date")}: </span>
              {new Intl.DateTimeFormat(locale === "en" ? "en-GB" : "tr-TR", {
                timeZone: "Europe/Istanbul",
                dateStyle: "medium",
                timeStyle: "short",
              }).format(new Date(booking.startsAt))}
            </p>
            {booking.locationName && (
              <p>
                <span className="text-text-muted">{t("location")}: </span>
                {booking.locationName}
                {booking.locationAddress ? ` — ${booking.locationAddress}` : ""}
              </p>
            )}
            {booking.priceSnapshot > 0 && (
              <p className="font-semibold text-primary">
                {formatPrice(booking.priceSnapshot, locale)}
                {booking.paymentModeSnapshot === "deposit" && booking.depositAmountSnapshot != null
                  ? ` (${t("status")}: ${formatPrice(booking.depositAmountSnapshot, locale)} kapora)`
                  : ""}
              </p>
            )}
          </div>

          <div className="flex flex-wrap gap-3 pt-2">
            {booking.status === "confirmed" && (
              <a
                href={icsHref}
                className="px-4 py-2 rounded-md bg-surface text-primary text-sm font-medium hover:bg-sage/40"
              >
                {t("downloadIcs")}
              </a>
            )}

            {booking.status === "pendingPayment" && (
              <button
                type="button"
                onClick={handleRetryPayment}
                className="px-5 py-2.5 rounded-md bg-accent text-white text-sm font-medium cursor-pointer"
              >
                {t("retryPayment")}
              </button>
            )}

            {booking.canCustomerCancel && (
              <button
                type="button"
                onClick={handleCancel}
                className="px-5 py-2.5 rounded-md border border-sage/60 text-sm cursor-pointer"
              >
                {t("cancelBooking")}
              </button>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
