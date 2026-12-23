"use client";

import { useEffect, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { ApiError } from "@/lib/auth-api";
import { BookingDto, bookingsApi } from "@/lib/bookings-api";
import { paymentsApi } from "@/lib/commerce-api";
import { formatPrice } from "@/lib/catalog-api";

export function MyBookingsClient() {
  const tAcc = useTranslations("accountPage");
  const tBk = useTranslations("bookingResult");
  const locale = useLocale();

  const [bookings, setBookings] = useState<BookingDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [errMsg, setErrMsg] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      setBookings(await bookingsApi.listMine(locale));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [locale]);

  const handleCancel = async (b: BookingDto) => {
    setErrMsg(null);
    try {
      await bookingsApi.cancel(b.referenceCode, { locale });
      await load();
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "Randevu iptal edilemedi.");
    }
  };

  const handlePay = async (b: BookingDto) => {
    setErrMsg(null);
    try {
      const res = await paymentsApi.initializeIyzico({
        bookingReferenceCode: b.referenceCode,
        guestEmail: b.contactEmail,
        locale,
      });
      window.location.href = res.paymentPageUrl;
    } catch (err) {
      setErrMsg(err instanceof ApiError ? err.message : "Ödeme başlatılamadı.");
    }
  };

  if (loading) return <p className="text-sm text-text-muted">...</p>;

  return (
    <div className="space-y-4">
      {errMsg && (
        <div className="p-3 rounded-lg bg-accent/10 border border-accent/30 text-sm text-accent-dark">
          {errMsg}
        </div>
      )}

      {bookings.length === 0 ? (
        <div className="bg-white/70 border border-sage/30 rounded-xl p-10 text-center text-text-muted font-sans space-y-4">
          <p>{tAcc("emptyBookings")}</p>
          <Link
            href="/atolye"
            className="inline-block px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm"
          >
            {locale === "en" ? "Explore Workshops" : "Atölyeleri Keşfet"}
          </Link>
        </div>
      ) : (
        <div className="space-y-4">
          {bookings.map((b) => (
            <div
              key={b.id}
              className="bg-white/85 border border-sage/30 rounded-2xl p-5 flex flex-col sm:flex-row sm:items-center justify-between gap-4"
            >
              <div className="space-y-1">
                <div className="flex flex-wrap items-center gap-2">
                  <Link
                    href={`/randevu/${b.referenceCode}`}
                    className="font-mono text-xs font-semibold text-primary underline underline-offset-2"
                  >
                    {b.referenceCode}
                  </Link>
                  <span className="text-xs px-2 py-0.5 rounded-full bg-surface text-primary">
                    {b.status}
                  </span>
                </div>
                <h2 className="font-serif text-xl text-primary">{b.serviceName}</h2>
                <p className="text-xs text-text-muted">
                  {new Intl.DateTimeFormat(locale === "en" ? "en-GB" : "tr-TR", {
                    timeZone: "Europe/Istanbul",
                    dateStyle: "medium",
                    timeStyle: "short",
                  }).format(new Date(b.startsAt))}{" "}
                  · {b.partySize} {locale === "en" ? "guest(s)" : "kişi"}
                  {b.locationName ? ` · ${b.locationName}` : ""}
                </p>
                {b.priceSnapshot > 0 && (
                  <p className="text-sm font-medium text-text">
                    {formatPrice(b.priceSnapshot, locale)}
                  </p>
                )}
              </div>

              <div className="flex flex-wrap gap-2">
                {b.status === "confirmed" && (
                  <a
                    href={`/api/v1/bookings/${encodeURIComponent(b.referenceCode)}/ics?locale=${encodeURIComponent(locale)}`}
                    className="px-3 py-1.5 rounded-md bg-surface text-primary text-xs font-medium"
                  >
                    {tBk("downloadIcs")}
                  </a>
                )}
                {b.status === "pendingPayment" && (
                  <button
                    type="button"
                    onClick={() => handlePay(b)}
                    className="px-4 py-1.5 rounded-md bg-accent text-white text-xs font-medium cursor-pointer"
                  >
                    {tBk("retryPayment")}
                  </button>
                )}
                {b.canCustomerCancel && (
                  <button
                    type="button"
                    onClick={() => handleCancel(b)}
                    className="px-3 py-1.5 rounded-md border border-sage/60 text-xs cursor-pointer"
                  >
                    {tBk("cancelBooking")}
                  </button>
                )}
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
