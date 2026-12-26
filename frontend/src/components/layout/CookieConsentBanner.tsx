"use client";

import { useEffect, useState } from "react";
import { useLocale } from "next-intl";
import { Link } from "@/i18n/routing";

const STORAGE_KEY = "seramik_cookie_consent_v1";

export function CookieConsentBanner() {
  const locale = useLocale();
  const [visible, setVisible] = useState(false);

  useEffect(() => {
    try {
      if (!localStorage.getItem(STORAGE_KEY)) {
        setVisible(true);
      }
    } catch {
      // ignore storage errors
    }
  }, []);

  if (!visible) return null;

  const accept = () => {
    try {
      localStorage.setItem(STORAGE_KEY, "accepted");
    } catch {
      // ignore
    }
    setVisible(false);
  };

  return (
    <div className="fixed bottom-4 left-4 right-4 sm:left-auto sm:right-6 sm:max-w-md z-50 rounded-xl border border-sage/40 bg-white/95 backdrop-blur p-4 shadow-lg font-sans text-xs text-text space-y-3">
      <p className="leading-relaxed text-text-muted">
        {locale === "en"
          ? "We use essential cookies for cart, session security, and language preferences."
          : "Sepet, oturum güvenliği ve dil tercihiniz için zorunlu çerezler kullanıyoruz."}
        {" "}
        <Link href="/kvkk" className="underline text-primary hover:text-primary-dark">
          {locale === "en" ? "Privacy Notice" : "KVKK Aydınlatma"}
        </Link>
      </p>
      <div className="flex justify-end">
        <button
          type="button"
          onClick={accept}
          className="px-4 py-1.5 rounded-lg bg-primary text-white text-xs font-medium hover:bg-primary/90 cursor-pointer"
        >
          {locale === "en" ? "Got it" : "Anladım"}
        </button>
      </div>
    </div>
  );
}
