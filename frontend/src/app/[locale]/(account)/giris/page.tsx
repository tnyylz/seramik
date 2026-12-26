"use client";

import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useLocale, useTranslations } from "next-intl";
import { useQueryClient } from "@tanstack/react-query";
import { Link, useRouter } from "@/i18n/routing";
import { ApiError, authApi } from "@/lib/auth-api";

export default function LoginPage() {
  const t = useTranslations("auth");
  const locale = useLocale();
  const router = useRouter();
  const queryClient = useQueryClient();

  const [serverError, setServerError] = useState<string | null>(null);
  const [needsTwoFactor, setNeedsTwoFactor] = useState(false);
  const [showPassword, setShowPassword] = useState(false);
  const [unconfirmedEmail, setUnconfirmedEmail] = useState<string | null>(null);
  const [resendMsg, setResendMsg] = useState<string | null>(null);

  const schema = z.object({
    email: z.string().email(t("invalidEmail")),
    password: z.string().min(1, t("required")),
    rememberMe: z.boolean().optional(),
    twoFactorCode: z.string().optional(),
  });

  type FormValues = z.infer<typeof schema>;

  const {
    register,
    handleSubmit,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { rememberMe: false },
  });

  useEffect(() => {
    try {
      const savedEmail = localStorage.getItem("seramik_remembered_email");
      if (savedEmail) {
        setValue("email", savedEmail);
        setValue("rememberMe", true);
      }
    } catch {
      // ignore storage errors
    }
  }, [setValue]);

  const onSubmit = async (values: FormValues) => {
    setServerError(null);
    setResendMsg(null);
    setUnconfirmedEmail(null);

    try {
      const res = await authApi.login({
        email: values.email,
        password: values.password,
        rememberMe: values.rememberMe ?? false,
        twoFactorCode: values.twoFactorCode || undefined,
      });

      if (res.requiresTwoFactor) {
        if (needsTwoFactor && values.twoFactorCode) {
          setServerError(
            locale === "en"
              ? "Invalid verification code. Please check your Authenticator app."
              : "Doğrulama kodu geçersiz. Authenticator uygulamanızdaki güncel 6 haneli kodu girin."
          );
        }
        setNeedsTwoFactor(true);
        return;
      }

      if (res.succeeded) {
        try {
          if (values.rememberMe) {
            localStorage.setItem("seramik_remembered_email", values.email);
          } else {
            localStorage.removeItem("seramik_remembered_email");
          }
        } catch {
          // ignore
        }
        await queryClient.invalidateQueries({ queryKey: ["auth", "me"] });
        if (res.requiresTwoFactorSetup) {
          router.push("/hesabim");
        } else {
          router.push("/hesabim");
        }
        router.refresh();
      }
    } catch (err) {
      if (err instanceof ApiError) {
        if (err.code === "email_not_confirmed") {
          setUnconfirmedEmail(values.email);
        }
        setServerError(err.message);
      } else {
        setServerError("Bir hata oluştu.");
      }
    }
  };

  const handleResend = async () => {
    if (!unconfirmedEmail) return;
    try {
      const r = await authApi.resendConfirmation({ email: unconfirmedEmail, locale });
      setResendMsg(r.message);
    } catch {
      // ignore
    }
  };

  return (
    <div className="min-h-screen bg-background flex items-center justify-center px-4 py-12">
      <div className="w-full max-w-md bg-white/80 border border-sage/30 rounded-xl p-8 space-y-6">
        <div className="text-center">
          <Link href="/" className="font-serif text-2xl text-primary font-semibold">
            Toprak &amp; Sır
          </Link>
          <h1 className="font-serif text-3xl text-text mt-4">{t("loginTitle")}</h1>
        </div>

        {serverError && (
          <div className="p-3 rounded-md bg-accent/10 border border-accent/30 text-sm text-accent-dark space-y-2">
            <p>{serverError}</p>
            {unconfirmedEmail && (
              <button
                type="button"
                onClick={handleResend}
                className="underline font-medium text-primary cursor-pointer"
              >
                {t("resendButton")}
              </button>
            )}
          </div>
        )}

        {resendMsg && (
          <div className="p-3 rounded-md bg-surface text-sm text-primary">
            {resendMsg}
          </div>
        )}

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

          <div>
            <label className="block text-sm font-sans text-text mb-1">{t("password")}</label>
            <div className="relative">
              <input
                type={showPassword ? "text" : "password"}
                {...register("password")}
                className="w-full px-3.5 py-2.5 pr-16 rounded-md border border-sage/50 bg-background focus:outline-none focus:border-primary"
              />
              <button
                type="button"
                onClick={() => setShowPassword((prev) => !prev)}
                className="absolute right-2.5 top-1/2 -translate-y-1/2 text-xs font-medium text-secondary hover:text-primary cursor-pointer"
              >
                {showPassword ? (locale === "en" ? "Hide" : "Gizle") : (locale === "en" ? "Show" : "Göster")}
              </button>
            </div>
            {errors.password && (
              <p className="text-xs text-accent-dark mt-1">{errors.password.message}</p>
            )}
          </div>

          {needsTwoFactor && (
            <div className="p-3 rounded-md bg-surface/70 border border-sage/40 space-y-2">
              <p className="text-xs text-text-muted">
                {locale === "en"
                  ? "Enter the 6-digit verification code sent to your email (or from your Authenticator app)."
                  : "E-posta adresinize gönderilen (veya Authenticator uygulamanızdaki) 6 haneli doğrulama kodunu girin."}
              </p>
              <label className="block text-sm font-sans text-text">{t("twoFactorCode")}</label>
              <input
                type="text"
                inputMode="numeric"
                autoFocus
                placeholder="123456"
                {...register("twoFactorCode")}
                className="w-full px-3.5 py-2 rounded-md border border-sage/50 bg-background focus:outline-none focus:border-primary"
              />
            </div>
          )}

          <div className="flex items-center justify-between text-sm">
            <label className="flex items-center gap-2 text-text-muted cursor-pointer">
              <input type="checkbox" {...register("rememberMe")} className="accent-primary" />
              <span>{t("rememberMe")}</span>
            </label>
            <Link href="/sifremi-unuttum" className="text-secondary hover:text-primary underline">
              {t("forgotLink")}
            </Link>
          </div>

          <button
            type="submit"
            disabled={isSubmitting}
            className="w-full py-3 rounded-md bg-primary text-text-on-primary font-sans font-medium hover:bg-primary-dark transition-colors disabled:opacity-60 cursor-pointer"
          >
            {t("loginButton")}
          </button>
        </form>

        <p className="text-center text-sm text-text-muted">
          {t("noAccount")}{" "}
          <Link href="/kayit" className="text-primary font-medium underline">
            {t("registerButton")}
          </Link>
        </p>
      </div>
    </div>
  );
}
