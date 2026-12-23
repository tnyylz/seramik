"use client";

import React, { useState } from "react";
import { useLocale } from "next-intl";

async function getCsrf(): Promise<string> {
  const res = await fetch("/api/v1/auth/csrf", { credentials: "include", cache: "no-store" });
  const data = (await res.json()) as { token: string };
  return data.token;
}

function formatTurkishPhone(raw: string): string {
  let digits = raw.replace(/\D/g, "");
  if (digits.startsWith("90") && digits.length > 10) {
    digits = "0" + digits.slice(2);
  } else if (digits.length > 0 && digits[0] === "5") {
    digits = "0" + digits;
  }
  digits = digits.slice(0, 11);
  if (digits.length <= 4) return digits;
  if (digits.length <= 7) return `${digits.slice(0, 4)} ${digits.slice(4)}`;
  if (digits.length <= 9) return `${digits.slice(0, 4)} ${digits.slice(4, 7)} ${digits.slice(7)}`;
  return `${digits.slice(0, 4)} ${digits.slice(4, 7)} ${digits.slice(7, 9)} ${digits.slice(9, 11)}`;
}

export function GiftCardPageClient() {
  const locale = useLocale();
  const [amount, setAmount] = useState("500");
  const [contactEmail, setContactEmail] = useState("");
  const [contactPhone, setContactPhone] = useState("");
  const [recipientEmail, setRecipientEmail] = useState("");
  const [recipientName, setRecipientName] = useState("");
  const [message, setMessage] = useState("");
  const [accepted, setAccepted] = useState(false);
  const [buying, setBuying] = useState(false);
  const [buyError, setBuyError] = useState<string | null>(null);

  const [checkCode, setCheckCode] = useState("");
  const [checking, setChecking] = useState(false);
  const [balanceResult, setBalanceResult] = useState<{
    valid: boolean;
    currentBalance: number;
    currency: string;
    lastFourChars?: string;
    expiresAt?: string;
  } | null>(null);

  const handlePurchase = async (e: React.FormEvent) => {
    e.preventDefault();
    setBuyError(null);
    setBuying(true);
    try {
      const csrf = await getCsrf();
      const res = await fetch("/api/v1/gift-cards/purchase", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
        body: JSON.stringify({
          amount: Number(amount),
          contactEmail,
          contactPhone,
          recipientEmail,
          recipientName,
          message: message || null,
          acceptedDistanceSales: accepted,
          acceptedPreInformation: accepted,
          locale,
        }),
      });
      if (!res.ok) {
        const err = (await res.json().catch(() => ({}))) as { detail?: string; title?: string };
        throw new Error(err.detail || err.title || "Hediye çeki oluşturulamadı.");
      }
      const created = (await res.json()) as { orderNumber: string };

      const initRes = await fetch("/api/v1/payments/iyzico/initialize", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
        body: JSON.stringify({
          orderNumber: created.orderNumber,
          guestEmail: contactEmail,
          locale,
        }),
      });
      if (!initRes.ok) {
        const initErr = (await initRes.json().catch(() => ({}))) as { detail?: string; title?: string };
        throw new Error(
          initErr.detail ||
            initErr.title ||
            `Sipariş (${created.orderNumber}) oluşturuldu ancak ödeme başlatılamadı.`
        );
      }
      const initData = (await initRes.json()) as { paymentPageUrl: string };
      window.location.href = initData.paymentPageUrl;
    } catch (err) {
      setBuyError(err instanceof Error ? err.message : "İşlem başarısız.");
    } finally {
      setBuying(false);
    }
  };

  const handleCheck = async (e: React.FormEvent) => {
    e.preventDefault();
    setChecking(true);
    setBalanceResult(null);
    try {
      const csrf = await getCsrf();
      const res = await fetch("/api/v1/gift-cards/check", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
        body: JSON.stringify({ code: checkCode }),
      });
      if (res.ok) {
        setBalanceResult(await res.json());
      }
    } finally {
      setChecking(false);
    }
  };

  return (
    <div className="max-w-5xl mx-auto px-4 sm:px-6 py-12 space-y-10">
      <div>
        <h1 className="font-serif text-4xl text-primary">Hediye Çeki</h1>
        <p className="text-sm text-text-muted mt-2">
          Sevdiklerinize el yapımı seramik deneyimi armağan edin veya mevcut çekinizin bakiyesini sorgulayın.
        </p>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-8">
        <form
          onSubmit={handlePurchase}
          className="lg:col-span-2 rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4"
        >
          <h2 className="font-serif text-2xl text-primary">Hediye Çeki Satın Al</h2>
          {buyError && (
            <div className="rounded-md bg-accent/15 border border-accent/40 p-3 text-xs text-accent-dark">
              {buyError}
            </div>
          )}
          <div>
            <label className="block text-xs font-medium mb-1">Tutar (TRY)</label>
            <div className="flex flex-wrap gap-2 mb-2">
              {["250", "500", "1000", "2500"].map((preset) => (
                <button
                  key={preset}
                  type="button"
                  onClick={() => setAmount(preset)}
                  className={`px-3 py-1.5 rounded-md border text-xs font-medium ${
                    amount === preset ? "bg-primary text-white border-primary" : "border-sage/50 bg-white"
                  }`}
                >
                  {preset} TRY
                </button>
              ))}
            </div>
            <input
              type="number"
              min="100"
              max="25000"
              value={amount}
              onChange={(e) => setAmount(e.target.value)}
              className="w-full rounded-md border border-sage/50 px-3 py-2 text-sm"
              required
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-medium mb-1">Sizin E-postanız</label>
              <input
                type="email"
                value={contactEmail}
                onChange={(e) => setContactEmail(e.target.value)}
                className="w-full rounded-md border border-sage/50 px-3 py-2 text-sm"
                required
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Telefonunuz</label>
              <input
                type="tel"
                inputMode="tel"
                autoComplete="tel"
                placeholder="05XX XXX XX XX"
                maxLength={14}
                pattern="05[0-9]{2}\s?[0-9]{3}\s?[0-9]{2}\s?[0-9]{2}"
                title="Lütfen geçerli bir Türkiye cep telefonu numarası girin (05XX XXX XX XX)"
                value={contactPhone}
                onChange={(e) => setContactPhone(formatTurkishPhone(e.target.value))}
                className="w-full rounded-md border border-sage/50 px-3 py-2 text-sm"
                required
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Alıcı Adı</label>
              <input
                type="text"
                value={recipientName}
                onChange={(e) => setRecipientName(e.target.value)}
                className="w-full rounded-md border border-sage/50 px-3 py-2 text-sm"
                required
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Alıcı E-postası</label>
              <input
                type="email"
                value={recipientEmail}
                onChange={(e) => setRecipientEmail(e.target.value)}
                className="w-full rounded-md border border-sage/50 px-3 py-2 text-sm"
                required
              />
            </div>
          </div>

          <div>
            <label className="block text-xs font-medium mb-1">Hediye Mesajınız</label>
            <textarea
              rows={2}
              value={message}
              onChange={(e) => setMessage(e.target.value)}
              className="w-full rounded-md border border-sage/50 px-3 py-2 text-sm"
            />
          </div>

          <label className="flex items-center gap-2 text-xs text-text-muted cursor-pointer">
            <input
              type="checkbox"
              checked={accepted}
              onChange={(e) => setAccepted(e.target.checked)}
              required
            />
            <span>Mesafeli satış sözleşmesini ve ön bilgilendirme formunu onaylıyorum.</span>
          </label>

          <button
            type="submit"
            disabled={buying}
            className="px-6 py-2.5 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark disabled:opacity-50"
          >
            {buying ? "Yönlendiriliyor..." : "Ödemeye Geç"}
          </button>
        </form>

        {/* Bakiye Sorgulama */}
        <form
          onSubmit={handleCheck}
          className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4 h-fit"
        >
          <h2 className="font-serif text-xl text-primary">Bakiye Sorgula</h2>
          <div>
            <label className="block text-xs font-medium mb-1">Hediye Çeki Kodu</label>
            <input
              type="text"
              value={checkCode}
              onChange={(e) => setCheckCode(e.target.value)}
              placeholder="SRM-XXXX-XXXX-XXXX"
              className="w-full rounded-md border border-sage/50 px-3 py-2 text-sm font-mono uppercase"
              required
            />
          </div>
          <button
            type="submit"
            disabled={checking}
            className="w-full py-2 rounded-md bg-primary text-white text-sm font-medium hover:bg-primary-light disabled:opacity-50"
          >
            {checking ? "Sorgulanıyor..." : "Sorgula"}
          </button>

          {balanceResult && (
            <div className="rounded-lg bg-surface/60 p-3 text-xs space-y-1">
              {balanceResult.valid ? (
                <>
                  <div className="font-semibold text-primary">
                    Geçerli · Bakiye: {balanceResult.currentBalance} {balanceResult.currency}
                  </div>
                  {balanceResult.expiresAt && (
                    <div className="text-text-muted">
                      Son kullanım: {new Date(balanceResult.expiresAt).toLocaleDateString("tr-TR")}
                    </div>
                  )}
                </>
              ) : (
                <div className="text-accent-dark">Hediye çeki geçersiz, kullanılmış veya süresi dolmuş.</div>
              )}
            </div>
          )}
        </form>
      </div>
    </div>
  );
}
