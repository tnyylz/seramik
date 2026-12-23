"use client";

import { useEffect, useMemo, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { useRouter } from "@/i18n/routing";
import { ApiError, fetchMe } from "@/lib/auth-api";
import {
  ServiceDetailDto,
  ServiceSessionDto,
  bookingsApi,
} from "@/lib/bookings-api";
import { paymentsApi } from "@/lib/commerce-api";
import { formatPrice } from "@/lib/catalog-api";

function toIstanbulDateKey(isoString: string): string {
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Europe/Istanbul",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).formatToParts(new Date(isoString));
  const y = parts.find((p) => p.type === "year")?.value;
  const m = parts.find((p) => p.type === "month")?.value;
  const d = parts.find((p) => p.type === "day")?.value;
  return `${y}-${m}-${d}`;
}

function formatIstanbulTime(isoString: string, locale: string): string {
  return new Intl.DateTimeFormat(locale === "en" ? "en-GB" : "tr-TR", {
    timeZone: "Europe/Istanbul",
    hour: "2-digit",
    minute: "2-digit",
  }).format(new Date(isoString));
}

export function ServiceBookingClient({ service }: { service: ServiceDetailDto }) {
  const t = useTranslations("workshopsPage");
  const locale = useLocale();
  const router = useRouter();

  const sessionsByDay = useMemo(() => {
    const map = new Map<string, ServiceSessionDto[]>();
    for (const s of service.upcomingSessions) {
      const key = toIstanbulDateKey(s.startsAt);
      const arr = map.get(key) ?? [];
      arr.push(s);
      map.set(key, arr);
    }
    return map;
  }, [service.upcomingSessions]);

  const firstAvailableDay = useMemo(() => {
    const first = service.upcomingSessions[0];
    return first ? toIstanbulDateKey(first.startsAt) : toIstanbulDateKey(new Date().toISOString());
  }, [service.upcomingSessions]);

  const [monthCursor, setMonthCursor] = useState<Date>(() => {
    const [y, m] = firstAvailableDay.split("-").map(Number);
    return new Date(y, (m || 1) - 1, 1);
  });
  const [selectedDateKey, setSelectedDateKey] = useState<string>(firstAvailableDay);
  const [selectedSessionId, setSelectedSessionId] = useState<string | null>(() => {
    const list = sessionsByDay.get(firstAvailableDay) ?? [];
    return list.find((x) => x.remainingCapacity > 0)?.id ?? null;
  });

  const [partySize, setPartySize] = useState(1);
  const [contactName, setContactName] = useState("");
  const [contactEmail, setContactEmail] = useState("");
  const [contactPhone, setContactPhone] = useState("");
  const [notes, setNotes] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    fetchMe()
      .then((res) => {
        if (res.authenticated && res.user) {
          setContactName(`${res.user.firstName} ${res.user.lastName}`.trim());
          setContactEmail(res.user.email);
        }
      })
      .catch(() => {});
  }, []);

  const daySessions = useMemo(
    () => sessionsByDay.get(selectedDateKey) ?? [],
    [sessionsByDay, selectedDateKey]
  );

  const selectedSession = useMemo(
    () => daySessions.find((s) => s.id === selectedSessionId) ?? null,
    [daySessions, selectedSessionId]
  );

  const handleSelectDay = (dayKey: string) => {
    setSelectedDateKey(dayKey);
    const list = sessionsByDay.get(dayKey) ?? [];
    const firstOpen = list.find((x) => x.remainingCapacity > 0);
    setSelectedSessionId(firstOpen?.id ?? null);
    setPartySize(1);
  };

  // Takvim günlerini üret
  const year = monthCursor.getFullYear();
  const month = monthCursor.getMonth();
  const daysInMonth = new Date(year, month + 1, 0).getDate();
  const firstWeekdayMon = (new Date(year, month, 1).getDay() + 6) % 7; // 0 = Pazartesi

  const calendarCells: (string | null)[] = [];
  for (let i = 0; i < firstWeekdayMon; i++) calendarCells.push(null);
  for (let d = 1; d <= daysInMonth; d++) {
    const mm = String(month + 1).padStart(2, "0");
    const dd = String(d).padStart(2, "0");
    calendarCells.push(`${year}-${mm}-${dd}`);
  }

  const totalPrice = Number((service.price * partySize).toFixed(2));
  const depositAmount = useMemo(() => {
    if (service.paymentMode !== "deposit") return null;
    if (service.depositType === "percentage") {
      return Number((totalPrice * ((service.depositAmount ?? 0) / 100)).toFixed(2));
    }
    return Math.min(totalPrice, Number(((service.depositAmount ?? 0) * partySize).toFixed(2)));
  }, [service.paymentMode, service.depositType, service.depositAmount, totalPrice, partySize]);

  const payableNow =
    service.paymentMode === "full"
      ? totalPrice
      : service.paymentMode === "deposit"
      ? depositAmount ?? totalPrice
      : 0;

  const ctaLabel =
    service.paymentMode === "deposit"
      ? t("ctaDeposit")
      : service.paymentMode === "none"
      ? t("ctaNone")
      : t("ctaFull");

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedSession) return;
    setError(null);
    setSubmitting(true);

    try {
      const booking = await bookingsApi.create({
        sessionId: selectedSession.id,
        partySize,
        contactName,
        contactEmail,
        contactPhone,
        notes: notes || null,
        locale,
      });

      if (booking.status === "pendingPayment") {
        try {
          const pay = await paymentsApi.initializeIyzico({
            bookingReferenceCode: booking.referenceCode,
            guestEmail: booking.contactEmail,
            locale,
          });
          window.location.href = pay.paymentPageUrl;
          return;
        } catch {
          router.push(`/randevu/${booking.referenceCode}`);
          return;
        }
      }

      router.push(`/randevu/${booking.referenceCode}`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Rezervasyon oluşturulamadı.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="grid grid-cols-1 lg:grid-cols-12 gap-8">
      {/* Sol: Ay Takvimi + Seçilen Günün Seansları */}
      <div className="lg:col-span-7 space-y-6">
        <div className="bg-white/80 border border-sage/30 rounded-2xl p-6 space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="font-serif text-xl text-primary">{t("calendarTitle")}</h2>
            <div className="flex items-center gap-2 text-sm">
              <button
                type="button"
                onClick={() => setMonthCursor(new Date(year, month - 1, 1))}
                className="px-2.5 py-1 rounded border border-sage/50 hover:bg-surface cursor-pointer"
              >
                ←
              </button>
              <span className="font-sans font-medium min-w-[120px] text-center">
                {monthCursor.toLocaleDateString(locale === "en" ? "en-US" : "tr-TR", {
                  month: "long",
                  year: "numeric",
                })}
              </span>
              <button
                type="button"
                onClick={() => setMonthCursor(new Date(year, month + 1, 1))}
                className="px-2.5 py-1 rounded border border-sage/50 hover:bg-surface cursor-pointer"
              >
                →
              </button>
            </div>
          </div>

          <div className="grid grid-cols-7 gap-1 text-center text-xs text-text-muted font-sans pb-1">
            {(locale === "en"
              ? ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]
              : ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"]
            ).map((d) => (
              <div key={d}>{d}</div>
            ))}
          </div>

          <div className="grid grid-cols-7 gap-1.5">
            {calendarCells.map((key, idx) => {
              if (!key) return <div key={`empty-${idx}`} />;
              const list = sessionsByDay.get(key) ?? [];
              const hasAny = list.length > 0;
              const hasOpen = list.some((s) => s.remainingCapacity > 0);
              const isSelected = key === selectedDateKey;
              const dayNum = Number(key.split("-")[2]);

              return (
                <button
                  key={key}
                  type="button"
                  disabled={!hasAny}
                  onClick={() => handleSelectDay(key)}
                  className={`py-2 rounded-lg text-sm font-sans transition-colors ${
                    isSelected
                      ? "bg-primary text-text-on-primary font-semibold"
                      : hasOpen
                      ? "bg-surface text-primary hover:bg-sage/50 font-medium cursor-pointer"
                      : hasAny
                      ? "bg-sage/20 text-text-muted line-through cursor-pointer"
                      : "text-text-muted/40 cursor-default"
                  }`}
                >
                  {dayNum}
                </button>
              );
            })}
          </div>
        </div>

        {/* Seçilen günün seansları */}
        <div className="bg-white/80 border border-sage/30 rounded-2xl p-6 space-y-4">
          <h3 className="font-serif text-xl text-primary">
            {t("sessionsForDay", { date: selectedDateKey })}
          </h3>

          {service.upcomingSessions.length === 0 ? (
            <p className="text-sm text-text-muted">{t("noUpcomingSessions")}</p>
          ) : daySessions.length === 0 ? (
            <p className="text-sm text-text-muted">{t("noSessionsDay")}</p>
          ) : (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              {daySessions.map((ses) => {
                const isFull = ses.remainingCapacity <= 0;
                const isSelected = ses.id === selectedSessionId;
                return (
                  <button
                    key={ses.id}
                    type="button"
                    disabled={isFull}
                    onClick={() => {
                      setSelectedSessionId(ses.id);
                      setPartySize(1);
                    }}
                    className={`p-4 rounded-xl border text-left transition-colors ${
                      isFull
                        ? "border-sage/30 bg-background/40 text-text-muted opacity-60 cursor-not-allowed"
                        : isSelected
                        ? "border-primary bg-surface/80 cursor-pointer"
                        : "border-sage/40 bg-background hover:border-primary/60 cursor-pointer"
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-mono font-semibold text-sm text-primary">
                        {formatIstanbulTime(ses.startsAt, locale)} –{" "}
                        {formatIstanbulTime(ses.endsAt, locale)}
                      </span>
                      <span
                        className={`text-xs px-2 py-0.5 rounded-full font-medium ${
                          isFull
                            ? "bg-accent/15 text-accent-dark"
                            : "bg-primary/10 text-primary"
                        }`}
                      >
                        {isFull
                          ? t("fullBadge")
                          : t("remainingSpots", {
                              remaining: ses.remainingCapacity,
                              total: ses.capacity,
                            })}
                      </span>
                    </div>
                    {ses.locationName && (
                      <p className="text-xs text-text-muted mt-1">{ses.locationName}</p>
                    )}
                  </button>
                );
              })}
            </div>
          )}
        </div>
      </div>

      {/* Sağ: Rezervasyon Formu */}
      <div className="lg:col-span-5">
        <form
          onSubmit={handleSubmit}
          className="bg-white/85 border border-sage/30 rounded-2xl p-6 space-y-5 sticky top-24"
        >
          <h2 className="font-serif text-2xl text-primary">{t("contactTitle")}</h2>

          {error && (
            <div className="p-3 rounded-lg bg-accent/10 border border-accent/30 text-sm text-accent-dark">
              {error}
            </div>
          )}

          <div className="space-y-1.5">
            <label htmlFor="party-size" className="block text-sm font-medium">
              {t("partySize")}
            </label>
            <select
              id="party-size"
              disabled={!selectedSession}
              value={partySize}
              onChange={(e) => setPartySize(Number(e.target.value))}
              className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
            >
              {Array.from(
                { length: Math.max(1, Math.min(selectedSession?.remainingCapacity ?? 1, 20)) },
                (_, i) => i + 1
              ).map((n) => (
                <option key={n} value={n}>
                  {n}
                </option>
              ))}
            </select>
          </div>

          <div className="space-y-1.5">
            <label htmlFor="bk-name" className="block text-sm font-medium">
              {t("name")} *
            </label>
            <input
              id="bk-name"
              type="text"
              required
              value={contactName}
              onChange={(e) => setContactName(e.target.value)}
              className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
            />
          </div>

          <div className="space-y-1.5">
            <label htmlFor="bk-email" className="block text-sm font-medium">
              {t("email")} *
            </label>
            <input
              id="bk-email"
              type="email"
              required
              value={contactEmail}
              onChange={(e) => setContactEmail(e.target.value)}
              className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
            />
          </div>

          <div className="space-y-1.5">
            <label htmlFor="bk-phone" className="block text-sm font-medium">
              {t("phone")} *
            </label>
            <input
              id="bk-phone"
              type="tel"
              required
              minLength={7}
              value={contactPhone}
              onChange={(e) => setContactPhone(e.target.value)}
              placeholder="+905..."
              className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
            />
          </div>

          <div className="space-y-1.5">
            <label htmlFor="bk-notes" className="block text-sm font-medium">
              {t("notes")}
            </label>
            <textarea
              id="bk-notes"
              rows={2}
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
            />
          </div>

          <div className="border-t border-sage/25 pt-4 space-y-1.5 text-sm">
            {service.price > 0 && (
              <div className="flex justify-between">
                <span className="text-text-muted">{t("totalAmount")}</span>
                <span className="font-medium">{formatPrice(totalPrice, locale)}</span>
              </div>
            )}
            {service.paymentMode === "deposit" && depositAmount !== null && (
              <>
                <div className="flex justify-between text-primary font-semibold">
                  <span>{t("payableNow")}</span>
                  <span>{formatPrice(depositAmount, locale)}</span>
                </div>
                <div className="flex justify-between text-xs text-text-muted">
                  <span>{t("remainingOnsite")}</span>
                  <span>{formatPrice(Math.max(0, totalPrice - depositAmount), locale)}</span>
                </div>
              </>
            )}
            {service.paymentMode === "full" && (
              <div className="flex justify-between text-primary font-semibold">
                <span>{t("payableNow")}</span>
                <span>{formatPrice(payableNow, locale)}</span>
              </div>
            )}
            <p className="text-xs text-text-muted pt-1">
              {t("cancellationRule", { hours: service.cancellationHours })}
            </p>
          </div>

          <button
            type="submit"
            disabled={!selectedSession || submitting}
            className={`w-full py-3 rounded-lg font-sans font-medium transition-colors cursor-pointer disabled:opacity-50 ${
              service.paymentMode === "none"
                ? "bg-primary text-text-on-primary hover:bg-primary-dark"
                : "bg-accent text-white hover:bg-accent-dark"
            }`}
          >
            {submitting ? t("submitting") : ctaLabel}
          </button>
        </form>
      </div>
    </div>
  );
}
