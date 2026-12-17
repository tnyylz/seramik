"use client";

import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";
import { authApi } from "@/lib/auth-api";

export default function ForgotPasswordPage() {
  const t = useTranslations("auth");
  const locale = useLocale();
  const [message, setMessage] = useState<string | null>(null);

  const schema = z.object({
    email: z.string().email(t("invalidEmail")),
  });

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<z.infer<typeof schema>>({ resolver: zodResolver(schema) });

  const onSubmit = async (values: z.infer<typeof schema>) => {
    const res = await authApi.forgotPassword({ email: values.email, locale });
    setMessage(res.message);
  };

  return (
    <div className="min-h-screen bg-background flex items-center justify-center px-4 py-12">
      <div className="w-full max-w-md bg-white/80 border border-sage/30 rounded-xl p-8 space-y-6">
        <h1 className="font-serif text-3xl text-primary text-center">{t("forgotTitle")}</h1>

        {message ? (
          <div className="p-4 rounded-md bg-surface text-sm text-primary space-y-3">
            <p>{message}</p>
            <Link href="/giris" className="inline-block underline font-medium">
              {t("loginButton")}
            </Link>
          </div>
        ) : (
          <form onSubmit={handleSubmit(onSubmit)} className="space-y-4">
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

            <button
              type="submit"
              disabled={isSubmitting}
              className="w-full py-3 rounded-md bg-primary text-text-on-primary font-sans font-medium hover:bg-primary-dark transition-colors cursor-pointer"
            >
              {t("sendResetLink")}
            </button>
          </form>
        )}
      </div>
    </div>
  );
}
