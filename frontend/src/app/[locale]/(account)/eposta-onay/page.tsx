"use client";

import { Suspense, useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { authApi } from "@/lib/auth-api";

function ConfirmEmailContent() {
  const t = useTranslations("auth");
  const searchParams = useSearchParams();
  const [status, setStatus] = useState<"loading" | "success" | "error">("loading");

  useEffect(() => {
    const userId = searchParams.get("userId");
    const token = searchParams.get("token");

    if (!userId || !token) {
      setStatus("error");
      return;
    }

    authApi
      .confirmEmail({ userId, token })
      .then(() => setStatus("success"))
      .catch(() => setStatus("error"));
  }, [searchParams]);

  return (
    <div className="w-full max-w-md bg-white/80 border border-sage/30 rounded-xl p-8 text-center space-y-5">
      <h1 className="font-serif text-3xl text-primary">{t("confirmTitle")}</h1>
      {status === "loading" && <p className="text-sm text-text-muted">{t("confirmChecking")}</p>}
      {status === "success" && (
        <div className="space-y-4">
          <p className="text-sm text-primary">{t("confirmSuccess")}</p>
          <Link
            href="/giris"
            className="inline-block px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm font-medium"
          >
            {t("loginButton")}
          </Link>
        </div>
      )}
      {status === "error" && (
        <p className="text-sm text-accent-dark">{t("confirmError")}</p>
      )}
    </div>
  );
}

export default function ConfirmEmailPage() {
  return (
    <div className="min-h-screen bg-background flex items-center justify-center px-4 py-12">
      <Suspense fallback={<div className="text-sm text-text-muted">...</div>}>
        <ConfirmEmailContent />
      </Suspense>
    </div>
  );
}
