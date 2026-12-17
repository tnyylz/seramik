"use client";

import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { ApiError, authApi } from "@/lib/auth-api";

export default function RegisterPage() {
  const t = useTranslations("auth");
  const locale = useLocale();
  const [serverError, setServerError] = useState<string | null>(null);
  const [successMsg, setSuccessMsg] = useState<string | null>(null);

  const schema = z.object({
    firstName: z.string().min(1, t("required")).max(100),
    lastName: z.string().min(1, t("required")).max(100),
    email: z.string().email(t("invalidEmail")),
    password: z
      .string()
      .min(8, t("passwordMin"))
      .regex(/[A-Z]/, t("passwordMin"))
      .regex(/[a-z]/, t("passwordMin"))
      .regex(/[0-9]/, t("passwordMin"))
      .regex(/[^a-zA-Z0-9]/, t("passwordMin")),
  });

  type FormValues = z.infer<typeof schema>;

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({ resolver: zodResolver(schema) });

  const onSubmit = async (values: FormValues) => {
    setServerError(null);
    setSuccessMsg(null);
    try {
      const res = await authApi.register({ ...values, locale });
      setSuccessMsg(res.message);
    } catch (err) {
      setServerError(err instanceof ApiError ? err.message : "Bir hata oluştu.");
    }
  };

  return (
    <div className="min-h-screen bg-background flex items-center justify-center px-4 py-12">
      <div className="w-full max-w-md bg-white/80 border border-sage/30 rounded-xl p-8 space-y-6">
        <div className="text-center">
          <Link href="/" className="font-serif text-2xl text-primary font-semibold">
            Toprak &amp; Sır
          </Link>
          <h1 className="font-serif text-3xl text-text mt-4">{t("registerTitle")}</h1>
        </div>

        {serverError && (
          <div className="p-3 rounded-md bg-accent/10 border border-accent/30 text-sm text-accent-dark">
            {serverError}
          </div>
        )}

        {successMsg ? (
          <div className="p-4 rounded-md bg-surface text-sm text-primary space-y-3">
            <p>{successMsg}</p>
            <Link href="/giris" className="inline-block underline font-medium">
              {t("loginButton")}
            </Link>
          </div>
        ) : (
          <form onSubmit={handleSubmit(onSubmit)} className="space-y-4">
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-sm font-sans text-text mb-1">{t("firstName")}</label>
                <input
                  type="text"
                  {...register("firstName")}
                  className="w-full px-3.5 py-2.5 rounded-md border border-sage/50 bg-background focus:outline-none focus:border-primary"
                />
                {errors.firstName && (
                  <p className="text-xs text-accent-dark mt-1">{errors.firstName.message}</p>
                )}
              </div>
              <div>
                <label className="block text-sm font-sans text-text mb-1">{t("lastName")}</label>
                <input
                  type="text"
                  {...register("lastName")}
                  className="w-full px-3.5 py-2.5 rounded-md border border-sage/50 bg-background focus:outline-none focus:border-primary"
                />
                {errors.lastName && (
                  <p className="text-xs text-accent-dark mt-1">{errors.lastName.message}</p>
                )}
              </div>
            </div>

            <div>
              <label className="block text-sm font-sans text-text mb-1">{t("email")}</label>
              <input
                type="email"
                {...register("email")}
                className="w-full px-3.5 py-2.5 rounded-md border border-sage/50 bg-background focus:outline-none focus:border-primary"
              />
              {errors.email && (
                <p className="text-xs text-accent-dark mt-1">{errors.email.message}</p>
              )}
            </div>

            <div>
              <label className="block text-sm font-sans text-text mb-1">{t("password")}</label>
              <input
                type="password"
                {...register("password")}
                className="w-full px-3.5 py-2.5 rounded-md border border-sage/50 bg-background focus:outline-none focus:border-primary"
              />
              {errors.password && (
                <p className="text-xs text-accent-dark mt-1">{errors.password.message}</p>
              )}
            </div>

            <button
              type="submit"
              disabled={isSubmitting}
              className="w-full py-3 rounded-md bg-primary text-text-on-primary font-sans font-medium hover:bg-primary-dark transition-colors disabled:opacity-60 cursor-pointer"
            >
              {t("registerButton")}
            </button>
          </form>
        )}

        <p className="text-center text-sm text-text-muted">
          {t("hasAccount")}{" "}
          <Link href="/giris" className="text-primary font-medium underline">
            {t("loginButton")}
          </Link>
        </p>
      </div>
    </div>
  );
}
