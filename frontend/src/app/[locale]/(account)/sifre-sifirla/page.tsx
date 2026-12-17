"use client";

import { Suspense, useState } from "react";
import { useSearchParams } from "next/navigation";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { ApiError, authApi } from "@/lib/auth-api";

function ResetPasswordForm() {
  const t = useTranslations("auth");
  const searchParams = useSearchParams();
  const email = searchParams.get("email") ?? "";
  const token = searchParams.get("token") ?? "";
  const [serverError, setServerError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  const schema = z.object({
    newPassword: z
      .string()
      .min(8, t("passwordMin"))
      .regex(/[A-Z]/, t("passwordMin"))
      .regex(/[a-z]/, t("passwordMin"))
      .regex(/[0-9]/, t("passwordMin"))
      .regex(/[^a-zA-Z0-9]/, t("passwordMin")),
  });

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<z.infer<typeof schema>>({ resolver: zodResolver(schema) });

  const onSubmit = async (values: z.infer<typeof schema>) => {
    setServerError(null);
    try {
      await authApi.resetPassword({ email, token, newPassword: values.newPassword });
      setDone(true);
    } catch (err) {
      setServerError(err instanceof ApiError ? err.message : "Bir hata oluştu.");
    }
  };

  return (
    <div className="w-full max-w-md bg-white/80 border border-sage/30 rounded-xl p-8 space-y-6">
      <h1 className="font-serif text-3xl text-primary text-center">{t("resetTitle")}</h1>

      {serverError && (
        <div className="p-3 rounded-md bg-accent/10 border border-accent/30 text-sm text-accent-dark">
          {serverError}
        </div>
      )}

      {done ? (
        <div className="p-4 rounded-md bg-surface text-sm text-primary space-y-3">
          <p>{t("resetButton")} ✓</p>
          <Link href="/giris" className="inline-block underline font-medium">
            {t("loginButton")}
          </Link>
        </div>
      ) : (
        <form onSubmit={handleSubmit(onSubmit)} className="space-y-4">
          <div>
            <label className="block text-sm font-sans text-text mb-1">{t("newPassword")}</label>
            <input
              type="password"
              {...register("newPassword")}
              className="w-full px-3.5 py-2.5 rounded-md border border-sage/50 bg-background focus:outline-none focus:border-primary"
            />
            {errors.newPassword && (
              <p className="text-xs text-accent-dark mt-1">{errors.newPassword.message}</p>
            )}
          </div>

          <button
            type="submit"
            disabled={isSubmitting}
            className="w-full py-3 rounded-md bg-primary text-text-on-primary font-sans font-medium hover:bg-primary-dark transition-colors cursor-pointer"
          >
            {t("resetButton")}
          </button>
        </form>
      )}
    </div>
  );
}

export default function ResetPasswordPage() {
  return (
    <div className="min-h-screen bg-background flex items-center justify-center px-4 py-12">
      <Suspense fallback={<div className="text-sm text-text-muted">...</div>}>
        <ResetPasswordForm />
      </Suspense>
    </div>
  );
}
