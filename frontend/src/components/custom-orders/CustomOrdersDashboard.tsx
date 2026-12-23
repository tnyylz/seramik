"use client";

import { useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { useLocale, useTranslations } from "next-intl";
import { Link, useRouter } from "@/i18n/routing";
import { ApiError } from "@/lib/auth-api";
import {
  CustomOrderDetailDto,
  CustomOrderSummaryDto,
  customOrdersApi,
} from "@/lib/custom-orders-api";
import { paymentsApi } from "@/lib/commerce-api";
import { formatPrice } from "@/lib/catalog-api";

export function CustomOrdersDashboard() {
  const t = useTranslations("customOrdersPage");
  const locale = useLocale();
  const router = useRouter();
  const searchParams = useSearchParams();
  const initialId = searchParams.get("id");

  const [list, setList] = useState<CustomOrderSummaryDto[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(initialId);
  const [detail, setDetail] = useState<CustomOrderDetailDto | null>(null);
  const [rejectReason, setRejectReason] = useState("");
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const loadList = async () => {
    setLoading(true);
    try {
      const items = await customOrdersApi.listMine();
      setList(items);
      if (!selectedId && items.length > 0) {
        setSelectedId(items[0].id);
      }
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadList();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  useEffect(() => {
    if (!selectedId) {
      setDetail(null);
      return;
    }
    customOrdersApi
      .getDetail(selectedId)
      .then(setDetail)
      .catch((err) => setError(err instanceof ApiError ? err.message : "Detay yüklenemedi."));
  }, [selectedId]);

  const handleAcceptQuote = async (quoteId: string) => {
    if (!detail) return;
    setBusy(true);
    setError(null);
    try {
      const res = await customOrdersApi.acceptQuote(detail.id, quoteId, locale);
      try {
        const pay = await paymentsApi.initializeIyzico({
          orderNumber: res.orderNumber,
          locale,
        });
        window.location.href = pay.paymentPageUrl;
      } catch {
        // iyzico key yoksa doğrudan sipariş/ödeme sayfasına yönlendir
        router.push(`/siparis/${res.orderNumber}`);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Teklif onaylanamadı.");
    } finally {
      setBusy(false);
    }
  };

  const handleRejectQuote = async (quoteId: string) => {
    if (!detail) return;
    setBusy(true);
    setError(null);
    try {
      const updated = await customOrdersApi.rejectQuote(detail.id, quoteId, rejectReason);
      setDetail(updated);
      setRejectReason("");
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Teklif reddedilemedi.");
    } finally {
      setBusy(false);
    }
  };

  const handleCancel = async () => {
    if (!detail) return;
    setBusy(true);
    setError(null);
    try {
      const updated = await customOrdersApi.cancel(detail.id);
      setDetail(updated);
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Talep iptal edilemedi.");
    } finally {
      setBusy(false);
    }
  };

  if (loading) {
    return <p className="text-sm text-text-muted font-sans">...</p>;
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h2 className="font-serif text-2xl text-primary">{t("myRequestsTitle")}</h2>
        <Link
          href="/ozel-siparis"
          className="px-4 py-2 rounded-md bg-primary text-text-on-primary text-sm font-sans hover:bg-primary-dark"
        >
          {t("newRequestButton")}
        </Link>
      </div>

      {error && (
        <div className="p-3 rounded-lg bg-accent/10 border border-accent/30 text-sm text-accent-dark font-sans">
          {error}
        </div>
      )}

      {list.length === 0 ? (
        <div className="bg-white/70 border border-sage/30 rounded-xl p-10 text-center text-text-muted font-sans">
          {t("emptyRequests")}
        </div>
      ) : (
        <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
          {/* Sol: Talepler */}
          <div className="lg:col-span-5 space-y-3">
            {list.map((item) => (
              <button
                key={item.id}
                type="button"
                onClick={() => setSelectedId(item.id)}
                className={`w-full text-left p-4 rounded-xl border transition-colors cursor-pointer ${
                  selectedId === item.id
                    ? "bg-surface/70 border-primary"
                    : "bg-white/80 border-sage/30 hover:border-sage"
                }`}
              >
                <div className="flex items-center justify-between gap-2 mb-1">
                  <span className="font-mono text-xs font-semibold text-primary">
                    {item.requestNumber}
                  </span>
                  <span className="text-xs px-2 py-0.5 rounded-full bg-surface text-primary font-medium">
                    {item.status}
                  </span>
                </div>
                <p className="text-sm text-text line-clamp-2">{item.descriptionPreview}</p>
                <p className="text-xs text-text-muted mt-2">
                  {new Date(item.createdAt).toLocaleDateString(locale === "en" ? "en-US" : "tr-TR")}
                </p>
              </button>
            ))}
          </div>

          {/* Sağ: Detay */}
          <div className="lg:col-span-7">
            {detail && (
              <div className="bg-white/85 border border-sage/30 rounded-2xl p-6 space-y-6">
                <div className="flex flex-wrap items-start justify-between gap-4 border-b border-sage/25 pb-4">
                  <div>
                    <p className="text-xs text-text-muted">{t("requestNumber")}</p>
                    <p className="font-mono font-semibold text-lg text-primary">
                      {detail.requestNumber}
                    </p>
                  </div>
                  <span className="px-3 py-1 rounded-full bg-surface text-primary text-xs font-semibold">
                    {detail.status}
                  </span>
                </div>

                <p className="text-sm text-text whitespace-pre-line">{detail.description}</p>

                {detail.linkedOrderNumber && (
                  <div className="p-3 rounded-lg bg-surface/60 flex items-center justify-between">
                    <span className="text-sm font-mono">{detail.linkedOrderNumber}</span>
                    <Link
                      href={`/siparis/${detail.linkedOrderNumber}`}
                      className="px-4 py-1.5 rounded-md bg-accent text-white text-xs font-medium"
                    >
                      {t("goToOrder")}
                    </Link>
                  </div>
                )}

                {detail.attachments.length > 0 && (
                  <div className="space-y-2">
                    <h3 className="text-sm font-semibold text-primary">{t("attachmentsTitle")}</h3>
                    <div className="grid grid-cols-3 sm:grid-cols-5 gap-2">
                      {detail.attachments.map((att) => (
                        <a
                          key={att.id}
                          href={`/api/v1/custom-orders/${detail.id}/attachments/${att.id}`}
                          target="_blank"
                          rel="noreferrer"
                          className="block aspect-square rounded-lg overflow-hidden border border-sage/30 bg-surface"
                        >
                          {/* eslint-disable-next-line @next/next/no-img-element */}
                          <img
                            src={`/api/v1/custom-orders/${detail.id}/attachments/${att.id}`}
                            alt={att.originalFileName}
                            className="w-full h-full object-cover"
                          />
                        </a>
                      ))}
                    </div>
                  </div>
                )}

                {detail.quotes.length > 0 && (
                  <div className="space-y-3">
                    <h3 className="text-sm font-semibold text-primary">{t("quotesTitle")}</h3>
                    {detail.quotes.map((q) => (
                      <div
                        key={q.id}
                        className="p-4 rounded-xl border border-sage/40 bg-background/60 space-y-3"
                      >
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <span className="font-mono text-xs text-text-muted">{q.quoteNumber}</span>
                          <span className="text-xs px-2 py-0.5 rounded bg-surface text-primary">
                            {q.status}
                          </span>
                        </div>
                        <div className="flex flex-wrap items-baseline justify-between gap-2">
                          <span className="font-serif text-xl text-primary">
                            {formatPrice(q.amount, locale)}
                          </span>
                          <span className="text-xs text-text-muted">
                            {t("estimatedDays", { days: q.estimatedProductionDays })} ·{" "}
                            {t("validUntil", {
                              date: new Date(q.validUntil).toLocaleDateString(
                                locale === "en" ? "en-US" : "tr-TR"
                              ),
                            })}
                          </span>
                        </div>
                        {q.note && <p className="text-sm text-text-muted">{q.note}</p>}

                        {q.status === "sent" && (
                          <div className="space-y-2 pt-2">
                            <div className="flex flex-wrap gap-2">
                              <button
                                type="button"
                                disabled={busy}
                                onClick={() => handleAcceptQuote(q.id)}
                                className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium cursor-pointer disabled:opacity-60"
                              >
                                {t("acceptQuote")}
                              </button>
                              <button
                                type="button"
                                disabled={busy}
                                onClick={() => handleRejectQuote(q.id)}
                                className="px-4 py-2 rounded-md border border-sage/60 text-sm cursor-pointer disabled:opacity-60"
                              >
                                {t("rejectQuote")}
                              </button>
                            </div>
                            <input
                              type="text"
                              value={rejectReason}
                              onChange={(e) => setRejectReason(e.target.value)}
                              placeholder={t("rejectReasonPlaceholder")}
                              className="w-full px-3 py-1.5 rounded border border-sage/40 bg-white text-xs"
                            />
                          </div>
                        )}
                      </div>
                    ))}
                  </div>
                )}

                {detail.statusHistory.length > 0 && (
                  <div className="space-y-2">
                    <h3 className="text-sm font-semibold text-primary">{t("timelineTitle")}</h3>
                    <ol className="space-y-2 border-l-2 border-sage/40 pl-4">
                      {detail.statusHistory.map((h) => (
                        <li key={h.id} className="text-xs font-sans space-y-0.5">
                          <div className="font-medium text-text">
                            {h.toStatus}{" "}
                            <span className="text-text-muted font-normal">
                              · {new Date(h.createdAt).toLocaleString(locale === "en" ? "en-US" : "tr-TR")}
                            </span>
                          </div>
                          {h.note && <div className="text-text-muted">{h.note}</div>}
                        </li>
                      ))}
                    </ol>
                  </div>
                )}

                {(detail.status === "pendingReview" ||
                  detail.status === "underReview" ||
                  detail.status === "quoteSent") && (
                  <div className="pt-2 border-t border-sage/25">
                    <button
                      type="button"
                      disabled={busy}
                      onClick={handleCancel}
                      className="text-xs text-accent-dark hover:underline cursor-pointer"
                    >
                      {t("cancelRequest")}
                    </button>
                  </div>
                )}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
